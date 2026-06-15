# D365 Record Renewal Plugin
### A Generic, Reusable Dynamics 365 Renewal / Clone Solution

---

## What This Does

This package provides a **fully configurable record renewal (clone) mechanism** for any Dynamics 365 entity.

When a user selects a designated "Renewal" status on any record:
1. A **confirmation popup** appears
2. On confirmation, a **child record (copy)** is created with all fields cloned
3. The **title is versioned** automatically (V1, V2, V3...)
4. **Related child table rows** are also cloned (optional, configurable)
5. The user is navigated to the new record in edit mode
6. A **concurrency guard** prevents duplicate records from multiple tabs

---

## Folder Structure

```
D365-Record-Renewal-Plugin/
│
├── README.md                          ← This file
│
├── Plugin/
│   ├── RecordRenewalAction.cs         ← C# Plugin (generic, fully configurable)
│   ├── RenewalConfiguration.cs        ← Configuration class
│   └── RecordRenewalAction.csproj     ← Project file reference
│
├── JavaScript/
│   └── RecordRenewal.js               ← Generic JS handler
│
├── Configuration/
│   └── renewal-config-sample.json     ← Sample configuration file
│
└── Documentation/
    ├── setup-guide.html               ← Step-by-step setup guide
    └── marketplace-description.md    ← AppSource / marketplace listing text
```

---

## Quick Setup (5 Steps)

1. **Create** a self-referential lookup field on your entity (e.g. `new_parentrecordid`)
2. **Create** a Custom Action named `new_RenewRecord` bound to your entity, output: `childRecordId (String)`
3. **Register** the plugin DLL in Plugin Registration Tool, step on your Custom Action
4. **Configure** the plugin step with unsecure config JSON (entity name, status values, fields to skip)
5. **Upload** `RecordRenewal.js` as web resource, bind `RecordRenewal.onStatusChange` to your status field onChange and `RecordRenewal.onFormLoad` to Form On Load

---

## Configuration (Unsecure Config JSON)

```json
{
  "entityLogicalName": "new_myentity",
  "titleFieldName": "new_name",
  "statusFieldName": "new_statusfield",
  "renewalStatusValue": 100000005,
  "childResetStatusValue": 100000001,
  "parentLookupFieldName": "new_parentrecordid",
  "autoNumberFieldName": "new_recordnumber",
  "relatedEntityConfig": {
    "entityLogicalName": "new_relatedrows",
    "parentLookupField": "new_parentid",
    "fieldsToCopy": [
      "new_field1",
      "new_field2",
      "new_field3"
    ]
  },
  "skipFields": [
    "new_approvalstatus",
    "new_workflowactive",
    "new_helperfield"
  ]
}
```

---

## Supported Features

| Feature | Supported |
|---|---|
| Any entity | ✅ |
| Any status field (custom or OOB) | ✅ |
| Versioned title (V1, V2, V3) | ✅ |
| Copy all fields | ✅ |
| Skip configurable fields | ✅ |
| Copy related child table rows | ✅ |
| Concurrency guard (multi-tab safe) | ✅ |
| Full plugin trace logging | ✅ |
| PCF grid refresh on child load | ✅ |

---

## Requirements

- Dynamics 365 / Dataverse environment
- .NET Framework 4.7.1
- Plugin Registration Tool (PRT)
- Power Apps / D365 form editor access
