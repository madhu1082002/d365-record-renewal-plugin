using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace D365.RecordRenewal.Plugin
{
    /// <summary>
    /// ╔══════════════════════════════════════════════════════════╗
    /// ║       D365 Generic Record Renewal Plugin                 ║
    /// ║       Version: 1.0.0                                     ║
    /// ║       Author:  D365 Record Renewal                       ║
    /// ╚══════════════════════════════════════════════════════════╝
    ///
    /// DESCRIPTION:
    ///   A fully configurable, reusable plugin that handles the
    ///   renewal (clone) of any Dynamics 365 / Dataverse entity record.
    ///
    /// HOW IT WORKS:
    ///   1. User selects a "Renewal" status on a record
    ///   2. JavaScript shows a confirmation popup
    ///   3. On OK, JavaScript calls this Custom Action
    ///   4. Plugin clones the record with versioned title (V1/V2/V3)
    ///   5. Optionally copies related child table rows
    ///   6. Returns child record GUID to JavaScript for navigation
    ///
    /// CONFIGURATION:
    ///   All entity names, field names, and status values are
    ///   configured via the Plugin Step's Unsecure Configuration
    ///   JSON field. No code changes required for different entities.
    ///
    /// REGISTRATION:
    ///   Message:    {your_custom_action_name}
    ///   Entity:     {your_entity_logical_name}
    ///   Stage:      Post-operation (40)
    ///   Mode:       Synchronous
    ///   Isolation:  Sandbox
    ///
    /// INPUT PARAMETERS:
    ///   Target (EntityReference) — the record being renewed
    ///
    /// OUTPUT PARAMETERS:
    ///   childRecordId (String) — GUID of the newly created child record
    /// </summary>
    public class RecordRenewalAction : IPlugin
    {
        // System fields that are ALWAYS skipped — never copied to child
        private static readonly HashSet<string> _systemSkipFields = new HashSet<string>
        {
            "createdon",
            "createdby",
            "createdonbehalfby",
            "modifiedon",
            "modifiedby",
            "modifiedonbehalfby",
            "versionnumber",
            "overriddencreatedon",
            "statecode",
            "statuscode",
            "owningteam",
            "owninguser",
            "owningbusinessunit",
            "importsequencenumber",
            "timezoneruleversionnumber",
            "utcconversiontimezonecode"
        };

        public void Execute(IServiceProvider serviceProvider)
        {
            // ── Boilerplate: resolve services
            var context = (IPluginExecutionContext)serviceProvider
                .GetService(typeof(IPluginExecutionContext));
            var serviceFactory = (IOrganizationServiceFactory)serviceProvider
                .GetService(typeof(IOrganizationServiceFactory));
            var service = serviceFactory.CreateOrganizationService(context.UserId);
            var tracer  = (ITracingService)serviceProvider
                .GetService(typeof(ITracingService));

            tracer.Trace("RecordRenewal: Plugin execution started.");

            try
            {
                // ── 1. Load and validate configuration from Unsecure Config
                var config = RenewalConfiguration.FromJson(context.SharedVariables.Contains("UnsecureConfig")
                    ? context.SharedVariables["UnsecureConfig"].ToString()
                    : context.InputParameters.Contains("UnsecureConfig")
                        ? context.InputParameters["UnsecureConfig"].ToString()
                        : GetUnsecureConfig(serviceProvider));

                config.Validate();
                tracer.Trace("RecordRenewal: Config loaded. Entity={0}, TitleField={1}, StatusField={2}",
                    config.EntityLogicalName, config.TitleFieldName, config.StatusFieldName);

                // ── 2. Get parent record reference from Target
                if (!context.InputParameters.Contains("Target"))
                    throw new InvalidPluginExecutionException("Target input parameter is missing.");

                var parentRef = context.InputParameters["Target"] as EntityReference;
                if (parentRef == null)
                    throw new InvalidPluginExecutionException("Target must be an EntityReference.");

                var parentId = parentRef.Id;
                tracer.Trace("RecordRenewal: Parent ID = {0}", parentId);

                // ── 3. Retrieve parent record with ALL columns
                var parent = service.Retrieve(config.EntityLogicalName, parentId, new ColumnSet(true));
                tracer.Trace("RecordRenewal: Parent record retrieved.");

                // ── 4. CONCURRENCY GUARD
                // If parent already has renewal status, return most recent child
                // This handles the case where multiple tabs click OK simultaneously
                var currentStatus = parent.GetAttributeValue<OptionSetValue>(config.StatusFieldName);
                if (currentStatus != null && currentStatus.Value == config.RenewalStatusValue)
                {
                    tracer.Trace("RecordRenewal: Parent already in renewal status. Checking for existing child.");

                    var concurrentQuery = new QueryExpression(config.EntityLogicalName)
                    {
                        ColumnSet = new ColumnSet(config.EntityLogicalName + "id"),
                        TopCount  = 1
                    };
                    concurrentQuery.Criteria.AddCondition(
                        config.ParentLookupFieldName, ConditionOperator.Equal, parentId);
                    concurrentQuery.AddOrder("createdon", OrderType.Descending);

                    var concurrent = service.RetrieveMultiple(concurrentQuery);
                    if (concurrent.Entities.Count > 0)
                    {
                        var existingChildId = concurrent.Entities[0].Id.ToString();
                        tracer.Trace("RecordRenewal: Returning existing child {0}. No duplicate created.", existingChildId);
                        context.OutputParameters["childRecordId"] = existingChildId;
                        return;
                    }
                }

                // ── 5. Count existing children to determine version number
                var childCountQuery = new QueryExpression(config.EntityLogicalName)
                {
                    ColumnSet = new ColumnSet(config.EntityLogicalName + "id")
                };
                childCountQuery.Criteria.AddCondition(
                    config.ParentLookupFieldName, ConditionOperator.Equal, parentId);

                var existingChildren = service.RetrieveMultiple(childCountQuery);
                var nextVersion      = existingChildren.Entities.Count + 1;
                tracer.Trace("RecordRenewal: Existing children = {0}. Next version = V{1}",
                    existingChildren.Entities.Count, nextVersion);

                // ── 6. Build versioned title
                // Strips existing "V1/V2/V3" suffix to prevent "Title V1 V2"
                var parentTitle = parent.GetAttributeValue<string>(config.TitleFieldName);
                if (string.IsNullOrEmpty(parentTitle)) parentTitle = "Record";
                var baseTitle = Regex.Replace(parentTitle, @"\s+V\d+$", "").Trim();
                var newTitle  = baseTitle + " V" + nextVersion;
                tracer.Trace("RecordRenewal: New title = '{0}'", newTitle);

                // ── 7. Build complete set of fields to skip
                var skipFields = new HashSet<string>(_systemSkipFields);

                // Add the entity PK
                skipFields.Add(config.EntityLogicalName + "id");

                // Add fields that are set explicitly on the child
                skipFields.Add(config.TitleFieldName);
                skipFields.Add(config.StatusFieldName);
                skipFields.Add(config.ParentLookupFieldName);

                // Add auto-number field (will be regenerated)
                if (!string.IsNullOrEmpty(config.AutoNumberFieldName))
                    skipFields.Add(config.AutoNumberFieldName);

                // Add caller-configured skip fields
                if (config.SkipFields != null)
                    foreach (var f in config.SkipFields)
                        skipFields.Add(f);

                tracer.Trace("RecordRenewal: Skip fields count = {0}", skipFields.Count);

                // ── 8. Clone all attributes from parent
                var child = new Entity(config.EntityLogicalName);
                var copiedCount = 0;
                foreach (var attr in parent.Attributes)
                {
                    if (skipFields.Contains(attr.Key)) continue;
                    child[attr.Key] = attr.Value;
                    copiedCount++;
                }
                tracer.Trace("RecordRenewal: Copied {0} attributes from parent.", copiedCount);

                // ── 9. Set child-specific overrides
                child[config.TitleFieldName]         = newTitle;
                child[config.StatusFieldName]        = new OptionSetValue(config.ChildResetStatusValue);
                child[config.ParentLookupFieldName]  = new EntityReference(
                    config.EntityLogicalName, parentId);

                // ── 10. Update parent status to Renewal FIRST (soft concurrency lock)
                // Any concurrent call arriving after this will hit the guard in step 4
                var parentUpdate = new Entity(config.EntityLogicalName, parentId);
                parentUpdate[config.StatusFieldName] = new OptionSetValue(config.RenewalStatusValue);
                service.Update(parentUpdate);
                tracer.Trace("RecordRenewal: Parent status updated to renewal value {0}.", config.RenewalStatusValue);

                // ── 11. Create the child record
                var childId = service.Create(child);
                tracer.Trace("RecordRenewal: Child record created. ID = {0}", childId);

                // ── 12. Copy related child table rows (optional)
                if (config.RelatedEntityConfig != null
                    && !string.IsNullOrEmpty(config.RelatedEntityConfig.EntityLogicalName)
                    && config.RelatedEntityConfig.FieldsToCopy != null
                    && config.RelatedEntityConfig.FieldsToCopy.Count > 0)
                {
                    CopyRelatedRows(service, tracer, config, parentId, childId);
                }

                // ── 13. Return child GUID to JavaScript
                context.OutputParameters["childRecordId"] = childId.ToString();
                tracer.Trace("RecordRenewal: COMPLETE. Child ID returned to JavaScript.");
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                tracer.Trace("RecordRenewal ERROR: {0}", ex.ToString());
                throw new InvalidPluginExecutionException(
                    "Record renewal failed: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Copies all configured related entity rows from parent to child.
        /// </summary>
        private void CopyRelatedRows(
            IOrganizationService service,
            ITracingService tracer,
            RenewalConfiguration config,
            Guid parentId,
            Guid childId)
        {
            var relConfig = config.RelatedEntityConfig;
            tracer.Trace("RecordRenewal: Starting related rows copy. RelatedEntity={0}", relConfig.EntityLogicalName);

            var query = new QueryExpression(relConfig.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(relConfig.FieldsToCopy.ToArray())
            };
            query.Criteria.AddCondition(
                relConfig.ParentLookupField, ConditionOperator.Equal, parentId);

            var rows = service.RetrieveMultiple(query);
            tracer.Trace("RecordRenewal: Found {0} related rows to copy.", rows.Entities.Count);

            foreach (var row in rows.Entities)
            {
                var newRow = new Entity(relConfig.EntityLogicalName);

                // Link to the new child record
                newRow[relConfig.ParentLookupField] = new EntityReference(
                    config.EntityLogicalName, childId);

                // Copy all configured fields
                foreach (var fieldName in relConfig.FieldsToCopy)
                {
                    if (row.Contains(fieldName) && row[fieldName] != null)
                        newRow[fieldName] = row[fieldName];
                }

                service.Create(newRow);
                tracer.Trace("RecordRenewal: Related row copied from {0}.", relConfig.EntityLogicalName);
            }

            tracer.Trace("RecordRenewal: All {0} related rows copied.", rows.Entities.Count);
        }

        /// <summary>
        /// Retrieves unsecure config from the plugin step registration.
        /// Falls back gracefully with a clear error message.
        /// </summary>
        private string GetUnsecureConfig(IServiceProvider serviceProvider)
        {
            try
            {
                var context = (IPluginExecutionContext)serviceProvider
                    .GetService(typeof(IPluginExecutionContext));

                // Try to get from PluginExecutionContext
                if (context.InputParameters.Contains("UnsecureConfig"))
                    return context.InputParameters["UnsecureConfig"].ToString();

                throw new InvalidPluginExecutionException(
                    "No configuration found. Please add the JSON configuration to the " +
                    "Unsecure Configuration field of the Plugin Step in Plugin Registration Tool.");
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch
            {
                throw new InvalidPluginExecutionException(
                    "Could not read plugin configuration. Please ensure the Unsecure Configuration JSON is set on the Plugin Step.");
            }
        }
    }
}
