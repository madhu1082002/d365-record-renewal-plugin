# D365 Record Renewal Plugin

**A generic, configuration-driven record renewal solution for Dynamics 365 and Power Apps Model-Driven Apps.**

---

## Overview

The D365 Record Renewal Plugin provides a fully reusable, zero-code-change mechanism to clone any Dynamics 365 entity record when a user initiates a renewal workflow.

Designed for organisations that manage long-running partnerships, contracts, engagements, or cases where records are periodically renewed and need to carry forward all existing data.

---

## Key Features

- **Works with any entity** — configure via JSON, no code changes
- **Versioned titles** — automatically appends V1, V2, V3 to the child record title
- **Full field copy** — all fields cloned including lookup fields
- **Related row copy** — optionally copies rows from a related child table
- **Confirmation popup** — user confirms before any record is created
- **Concurrency safe** — prevents duplicate records when multiple users act simultaneously
- **Status management** — parent status updated automatically, child starts at configured status
- **PCF grid refresh** — triggers PCF controls to re-render on child record load
- **Full trace logging** — all steps logged to D365 Plugin Trace Log for debugging
- **No hardcoded values** — 100% driven by configuration JSON

---

## What's Included

| File | Description |
|---|---|
| `RecordRenewalAction.cs` | C# Plugin — core renewal logic |
| `RenewalConfiguration.cs` | Configuration deserializer and validator |
| `RecordRenewal.js` | JavaScript handler — popup, action call, navigation |
| `renewal-config-sample.json` | Sample configuration JSON |
| `setup-guide.html` | Step-by-step installation and setup guide |

---

## Requirements

- Dynamics 365 Online or Dataverse environment
- .NET Framework 4.7.1
- Plugin Registration Tool (PRT) or XrmToolBox
- Power Apps / Model-Driven App form editor access

---

## Setup Time

Approximately **30–45 minutes** per entity after initial setup.

---

## Use Cases

- **Partnership renewals** — CD/NGO sector engagement tracking
- **Contract renewals** — legal and procurement workflows
- **Case renewals** — service desk and support workflows
- **Project renewals** — project management entities
- **Any record** that follows a renewal/versioning lifecycle

---

## Support

For configuration help, bug reports, or feature requests, refer to the setup guide included in the package.
