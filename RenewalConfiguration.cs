using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.IO;
using System.Text;

namespace D365.RecordRenewal.Plugin
{
    /// <summary>
    /// Deserialized from the Plugin Step Unsecure Configuration JSON.
    /// Paste your JSON config in the Plugin Registration Tool step's
    /// "Unsecure Configuration" field.
    /// </summary>
    [DataContract]
    public class RenewalConfiguration
    {
        /// <summary>
        /// Logical name of the entity being renewed.
        /// Example: "new_engagement", "opportunity", "account"
        /// </summary>
        [DataMember(Name = "entityLogicalName")]
        public string EntityLogicalName { get; set; }

        /// <summary>
        /// Logical name of the primary name / title field.
        /// This field gets versioned: "Title V1", "Title V2" etc.
        /// Example: "new_name", "name", "title"
        /// </summary>
        [DataMember(Name = "titleFieldName")]
        public string TitleFieldName { get; set; }

        /// <summary>
        /// Logical name of the status field (custom OptionSet).
        /// Example: "new_statusfield", "statuscode"
        /// </summary>
        [DataMember(Name = "statusFieldName")]
        public string StatusFieldName { get; set; }

        /// <summary>
        /// Integer value of the "Renewal" option in the status OptionSet.
        /// This is the value that TRIGGERS the renewal.
        /// Example: 963740005
        /// </summary>
        [DataMember(Name = "renewalStatusValue")]
        public int RenewalStatusValue { get; set; }

        /// <summary>
        /// Integer value to set on the CHILD record's status after creation.
        /// Example: 963740001 (first active status)
        /// </summary>
        [DataMember(Name = "childResetStatusValue")]
        public int ChildResetStatusValue { get; set; }

        /// <summary>
        /// Logical name of the self-referential lookup field on the entity.
        /// This links the child record back to the parent.
        /// Must be created manually before deployment.
        /// Example: "new_parentrecordid"
        /// </summary>
        [DataMember(Name = "parentLookupFieldName")]
        public string ParentLookupFieldName { get; set; }

        /// <summary>
        /// Optional. Logical name of an auto-number / unique code field
        /// that should be CLEARED on the child (will auto-generate).
        /// Example: "new_recordnumber"
        /// Leave empty string if not applicable.
        /// </summary>
        [DataMember(Name = "autoNumberFieldName")]
        public string AutoNumberFieldName { get; set; }

        /// <summary>
        /// Optional. Configuration for copying related child table rows.
        /// Leave null if no related rows need to be copied.
        /// </summary>
        [DataMember(Name = "relatedEntityConfig")]
        public RelatedEntityConfiguration RelatedEntityConfig { get; set; }

        /// <summary>
        /// Optional. Additional field logical names to skip when cloning.
        /// System fields and the fields above are already skipped automatically.
        /// Add any approval flags, workflow helpers, computed fields here.
        /// </summary>
        [DataMember(Name = "skipFields")]
        public List<string> SkipFields { get; set; }

        // ── Deserialise from JSON string ──────────────────────────────
        public static RenewalConfiguration FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                throw new ArgumentException("Plugin configuration JSON is empty. Please provide configuration in the Unsecure Config field of the Plugin Step.");

            try
            {
                var serializer = new DataContractJsonSerializer(typeof(RenewalConfiguration));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    return (RenewalConfiguration)serializer.ReadObject(stream);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Failed to parse plugin configuration JSON. Please check the Unsecure Config field. Error: " + ex.Message);
            }
        }

        // ── Validate required fields ──────────────────────────────────
        public void Validate()
        {
            var errors = new List<string>();

            if (string.IsNullOrEmpty(EntityLogicalName))
                errors.Add("entityLogicalName is required.");
            if (string.IsNullOrEmpty(TitleFieldName))
                errors.Add("titleFieldName is required.");
            if (string.IsNullOrEmpty(StatusFieldName))
                errors.Add("statusFieldName is required.");
            if (RenewalStatusValue == 0)
                errors.Add("renewalStatusValue must be a non-zero integer.");
            if (ChildResetStatusValue == 0)
                errors.Add("childResetStatusValue must be a non-zero integer.");
            if (string.IsNullOrEmpty(ParentLookupFieldName))
                errors.Add("parentLookupFieldName is required.");

            if (errors.Count > 0)
                throw new InvalidOperationException(
                    "Plugin configuration errors: " + string.Join(", ", errors));
        }
    }

    [DataContract]
    public class RelatedEntityConfiguration
    {
        /// <summary>
        /// Logical name of the related (child) entity to copy rows from.
        /// Example: "new_relatedrows"
        /// </summary>
        [DataMember(Name = "entityLogicalName")]
        public string EntityLogicalName { get; set; }

        /// <summary>
        /// Logical name of the lookup field on the related entity
        /// that points back to the main entity.
        /// Example: "new_parentid"
        /// </summary>
        [DataMember(Name = "parentLookupField")]
        public string ParentLookupField { get; set; }

        /// <summary>
        /// List of field logical names to copy from each related row.
        /// </summary>
        [DataMember(Name = "fieldsToCopy")]
        public List<string> FieldsToCopy { get; set; }
    }
}
