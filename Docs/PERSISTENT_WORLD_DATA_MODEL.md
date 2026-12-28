# Persistent world data model

Status: schema plan only. The current prototype persists account records in a single-instance JSON file. The tables below are the proposed PostgreSQL model and are not yet implemented.

## Core entities
| Table | Key fields | Purpose |
| --- | --- | --- |
| accounts | id, username_normalized, password_hash, created_at, status | Login identity and account state |
| characters | id, account_id, display_name, created_at, last_seen_at | Player character profile |
| character_state | character_id, position, heading, world_id, interior_id, updated_at | Last safe saved character state |
| wallets | character_id, balance_minor, currency_code, version | Current server-owned balance |
| transactions | id, idempotency_key, character_id, amount_minor, reason, created_at | Append-only money ledger |
| vehicle_definitions | id, model_key, display_name, metadata | Server-approved vehicle catalog |
| owned_vehicles | id, owner_character_id, definition_id, garage_id, state, created_at | Player-owned vehicles |
| properties | id, property_key, world_id, interior_id, price_minor, status | Buyable property catalog |
| property_ownership | property_id, owner_character_id, acquired_at | Current property ownership |
| garages | id, owner_character_id, property_id, capacity | Player garage ownership and capacity |
| garage_slots | garage_id, slot_index, owned_vehicle_id | Vehicle storage |
| gangs | id, name_normalized, founder_character_id, created_at | Player-created gangs |
| gang_members | gang_id, character_id, role, joined_at | Gang membership and role |
| audit_events | id, actor_character_id, action, target_id, metadata, created_at | Security and economy audit trail |

## Invariants
- accounts.username_normalized is unique.
- Each character belongs to exactly one account in the first version.
- Wallet balance cannot be negative unless a future explicit credit system is designed.
- transactions.idempotency_key is unique. Retrying a request cannot charge or credit twice.
- A transaction updates the wallet and appends the ledger row in one database transaction.
- Ownership transfer locks the affected asset row and verifies the current owner before changing it.
- A vehicle may occupy at most one garage slot and cannot be stored in a full or unowned garage.
- Property ownership and garage capacity are checked on the server, never trusted from client UI.
- Deleting an account must follow a documented retention/anonymization policy and cannot silently corrupt the economy ledger.

## Money representation
Store currency as integer minor units, never floating point. Pick and document the in-game currency and display conversion before implementation. The client sends purchase intent (asset ID and idempotency key), not a price or resulting balance. The server reads the authoritative catalog price and checks funds.

## Migration plan
1. Keep the existing JSON account store only for the private prototype.
2. Add PostgreSQL migrations and repository interfaces.
3. Import test accounts in a controlled development migration.
4. Add integration tests for duplicate usernames, concurrent purchases, duplicate idempotency keys, ownership transfer, and rollback.
5. Add automated backups and prove restore to a clean database.
6. Only then make PostgreSQL the source of truth for public testing.

## Not implemented
None of these PostgreSQL tables or economy operations are currently part of the running server. This document is a design contract for the later economy milestone.
