// ================================================================
// D365 Generic Record Renewal
// Version   : 1.0.0
// Compatible: Dynamics 365 / Power Apps Model-Driven Apps
//
// SETUP:
//   1. Upload this file as a Web Resource
//   2. Add to your entity Main Form's libraries
//   3. Bind onStatusChange to your status field On Change event
//   4. Bind onFormLoad to the Form On Load event
//   5. Configure the RENEWAL_CONFIG object below for your entity
//
// FUNCTIONS TO BIND:
//   - RecordRenewal.onStatusChange  → field On Change (status field)
//   - RecordRenewal.onFormLoad      → Form On Load
//   ✅ Both require: Pass execution context as first parameter
// ================================================================

var RecordRenewal = (function () {

    // ============================================================
    // CONFIGURATION — Edit these values for your entity
    // ============================================================
    var CONFIG = {
        // Logical name of the entity
        entityLogicalName:    "new_myentity",

        // Logical name of the status field
        statusFieldName:      "new_mystatus",

        // Integer value of the "Renewal" option in the status field
        renewalStatusValue:   100000005,

        // Name of the Custom Action (from Power Apps Process)
        // Must match exactly including publisher prefix
        customActionName:     "new_RenewRecord",

        // Output parameter name from the Custom Action
        outputParamName:      "childRecordId",

        // Logical name of the parent lookup field
        // (self-referential lookup you created)
        parentLookupField:    "new_parentrecordid",

        // Field that triggers PCF grid refresh on child load
        // Set to null if not needed
        pcfTriggerField:      "new_projectcount",

        // Popup text shown to the user before creating the copy
        popupTitle:           "Record Renewal",
        popupText:            "With the record renewal, a new copy will be created with prefilled fields for you to update.",
        popupConfirmLabel:    "OK",
        popupCancelLabel:     "Cancel",

        // Loading spinner message
        loadingMessage:       "Creating renewal record..."
    };
    // ============================================================
    // END CONFIGURATION
    // ============================================================

    var _previousStatusValue = null;

    // ──────────────────────────────────────────────────────────────
    // onFormLoad
    // Bind to: Form → Events → On Load
    // Purpose: Detects if this is a renewal child record and triggers
    //          PCF grid refresh by firing onChange on pcfTriggerField
    // ──────────────────────────────────────────────────────────────
    function onFormLoad(executionContext) {
        var formContext = executionContext.getFormContext();
        var recordId    = formContext.data.entity.getId();

        if (!recordId) return;

        var cleanId = recordId.replace(/{|}/g, "");

        // Use WebApi to check if parent lookup has a value
        // (field may not be on the form itself)
        Xrm.WebApi.retrieveRecord(
            CONFIG.entityLogicalName,
            cleanId,
            "?$select=_" + CONFIG.parentLookupField + "_value"
        ).then(function(result) {

            var parentId = result["_" + CONFIG.parentLookupField + "_value"];
            if (!parentId) return; // Not a renewal child — nothing to do

            // Is a renewal child — trigger PCF grid refresh
            if (CONFIG.pcfTriggerField) {
                var triggerAttr = formContext.getAttribute(CONFIG.pcfTriggerField);
                if (triggerAttr) {
                    var val = triggerAttr.getValue();
                    if (val !== null && val !== undefined) {
                        triggerAttr.setValue(val);
                        triggerAttr.fireOnChange();
                    }
                }
            }

        }).catch(function(error) {
            // Non-critical — silently fail so form load isn't blocked
            console.log("RecordRenewal.onFormLoad warning: " + (error.message || error));
        });
    }

    // ──────────────────────────────────────────────────────────────
    // onStatusChange
    // Bind to: Status field → On Change event
    // Purpose: Detects renewal status selection, shows popup,
    //          calls Custom Action, navigates to child record
    // ──────────────────────────────────────────────────────────────
    function onStatusChange(executionContext) {
        var formContext = executionContext.getFormContext();
        var statusAttr  = formContext.getAttribute(CONFIG.statusFieldName);

        if (!statusAttr) return;

        var newValue = statusAttr.getValue();

        // Only act when the renewal status is selected
        if (newValue !== CONFIG.renewalStatusValue) return;

        // Store previous value in case user cancels or action fails
        _previousStatusValue = statusAttr.getInitialValue
            ? statusAttr.getInitialValue()
            : null;

        // Show confirmation popup
        Xrm.Navigation.openConfirmDialog({
            title:              CONFIG.popupTitle,
            text:               CONFIG.popupText,
            confirmButtonLabel: CONFIG.popupConfirmLabel,
            cancelButtonLabel:  CONFIG.popupCancelLabel
        }).then(function(result) {
            if (result.confirmed === true) {
                _executeRenewal(formContext);
            } else {
                // User cancelled — revert status
                statusAttr.setValue(_previousStatusValue);
            }
        }).catch(function() {
            statusAttr.setValue(_previousStatusValue);
        });
    }

    // ──────────────────────────────────────────────────────────────
    // _executeRenewal (private)
    // Calls the Custom Action and navigates to the new child record
    // ──────────────────────────────────────────────────────────────
    function _executeRenewal(formContext) {
        var recordId = formContext.data.entity.getId().replace(/{|}/g, "");

        var request = {
            entity: {
                entityType: CONFIG.entityLogicalName,
                id:         recordId
            },
            getMetadata: function() {
                return {
                    boundParameter:  "entity",
                    operationType:   0,
                    operationName:   CONFIG.customActionName,
                    parameterTypes:  {
                        "entity": {
                            typeName:           "mscrm." + CONFIG.entityLogicalName,
                            structuralProperty: 5
                        }
                    }
                };
            }
        };

        Xrm.Utility.showProgressIndicator(CONFIG.loadingMessage);

        Xrm.WebApi.online.execute(request)
            .then(function(response) {
                return response.json();
            })
            .then(function(data) {
                Xrm.Utility.closeProgressIndicator();

                var childId = data[CONFIG.outputParamName];

                if (!childId) {
                    _showError("Record was renewed but the new record ID could not be retrieved. Please search for the new record manually.");
                    return;
                }

                // Open the newly created child record in edit mode
                Xrm.Navigation.openForm({
                    entityName: CONFIG.entityLogicalName,
                    entityId:   childId,
                    formType:   2 // Edit form
                });
            })
            .catch(function(error) {
                Xrm.Utility.closeProgressIndicator();

                // Revert status on failure
                var statusAttr = formContext.getAttribute(CONFIG.statusFieldName);
                if (statusAttr && _previousStatusValue !== null) {
                    statusAttr.setValue(_previousStatusValue);
                }

                _showError("Could not create the renewal record.\n" + (error.message || error));
            });
    }

    // ──────────────────────────────────────────────────────────────
    // _showError (private)
    // ──────────────────────────────────────────────────────────────
    function _showError(message) {
        Xrm.Navigation.openAlertDialog({
            title: "Renewal Error",
            text:  message
        });
    }

    // ── Public API ─────────────────────────────────────────────────
    return {
        onStatusChange: onStatusChange,
        onFormLoad:     onFormLoad
    };

})();
