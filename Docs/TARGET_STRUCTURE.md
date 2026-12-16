# Trận Ký Loạn Thế · Target structure and architecture

This document defines target ownership and acceptance. For implemented paths and deviations see [SOURCE_STRUCTURE.md](SOURCE_STRUCTURE.md). Progress and evidence remain in [TASKS.md](../TASKS.md) and [FEATURE_MATRIX.csv](../FEATURE_MATRIX.csv).

## II. MANDATORY ARCHITECTURE

Preserve the existing technology stack and architectural foundations:

- C# .NET 10 game server.
- Modular Monolith architecture.
- SQLite.
- One primary Cocos/Lua gameplay client.
- Existing Android Java Bridge.
- Server-authoritative gameplay.
- Data-driven game design.
- Git checkpoints and regression testing.

Do not migrate to another technology stack or introduce parallel solutions, clients, or database implementations without a legitimate technical justification.

## III. TARGET PROJECT STRUCTURE
```text
TranKyLoanThe/
├── Client/
│   ├── src/
│   │   ├── Android/
│   │   └── Lua/
│   ├── Runtime/
│   ├── Config/
│   ├── Tooling/
│   └── README.md
│
├── Server/
│   ├── TranKyLoanThe.sln
│   ├── src/
│   │   ├── GameServer.Host/
│   │   ├── GameServer.Core/
│   │   ├── GameServer.Protocol/
│   │   ├── GameServer.Persistence/
│   │   ├── GameServer.Configuration/
│   │   ├── GameServer.Modules/
│   │   └── GameServer.Battle/
│   └── tests/
│
├── Resources/
│   ├── Baseline/
│   ├── Local/
│   ├── Manifests/
│   ├── sources.json
│   └── README.md
│
├── Config/
│   ├── Server/
│   ├── Baseline/
│   ├── Gameplay/
│   │   ├── Characters/
│   │   ├── Heroes/
│   │   ├── Items/
│   │   ├── Equipment/
│   │   ├── Skills/
│   │   ├── Buffs/
│   │   ├── Attributes/
│   │   ├── Monsters/
│   │   ├── NPCs/
│   │   ├── Battle/
│   │   ├── Campaign/
│   │   ├── Dungeon/
│   │   ├── Recruitment/
│   │   ├── Rewards/
│   │   ├── Shop/
│   │   ├── Mission/
│   │   ├── Achievement/
│   │   ├── Activities/
│   │   ├── VIP/
│   │   ├── Guild/
│   │   ├── Arena/
│   │   └── Unlocks/
│   ├── Localization/
│   ├── Manifests/
│   └── Examples/
│
├── Database/
│   ├── Schema/
│   ├── Migrations/
│   ├── Seeds/
│   ├── Fixtures/
│   └── README.md
│
├── Runtime/
│   ├── Players/
│   ├── Config/
│   ├── Logs/
│   ├── Backups/
│   ├── Cache/
│   └── Temp/
│
├── Release/
├── Tools/
├── Scripts/
├── Build/
├── Docs/
├── Reports/
├── AGENTS.md
├── TASKS.md
├── FEATURE_MATRIX.csv
├── PENDING_USER_ACTIONS.md
├── README.md
└── .gitignore
```

This structure defines the target organization and ownership of project components. It does not require immediately creating every listed directory, particularly empty directories.

Any technically necessary deviations must be justified and documented in `Docs/SOURCE_STRUCTURE.md`.

Requirements:

- Clearly separate source code, resources, configuration, databases, runtime data, and build artifacts.
- Establish one authoritative location for each component.
- Avoid duplicate source implementations or configuration files with overlapping responsibilities.
- Prefer relative paths and configurable resource locations.
- Reduce mandatory dependencies on absolute paths such as `C:/GameAssets`.
- Do not move, overwrite, or modify original reference data.
- Perform structural changes in dependency-aware groups and verify affected functionality after each change.

## IV. SERVER SOURCE CODE ORGANIZATION

Develop `GameServer.Modules` according to actual gameplay responsibilities:
```
GameServer.Modules/
├── Account/
├── Character/
├── Economy/
├── Inventory/
├── Hero/
├── Formation/
├── Equipment/
├── Progression/
├── Recruitment/
├── Campaign/
├── Dungeon/
├── Shop/
├── Mission/
├── Achievement/
├── Activity/
├── VIP/
├── Mail/
├── Guild/
├── Arena/
└── Ranking/
```

Separate Application, Domain, Validation, and other components where technically appropriate.

Review Catalogs, Repositories, Services, partial classes, the Android Bridge, and Lua controllers that are becoming excessively large or accumulating unrelated responsibilities.

Pay particular attention to:

- `AssetCatalog`
- `SqliteAssetRepository`
- `LocalServer.java`
- `formation_controls.lua`

Split components only when doing so improves maintainability, responsibility boundaries, or testability.

Avoid cosmetic refactoring, unnecessary interfaces, excessive abstraction, and architectural complexity without practical benefits.

The Battle Engine must remain independently testable without requiring HTTP, UI, or live operational databases.

## V. ASSETS AND RESOURCE MANAGEMENT — HIGH PRIORITY

Complete a centralized resource management system.

The resource library must support logical classification and lookup according to the following structure:
```
Assets/
├── Icons/
│   ├── Items/
│   ├── Heroes/
│   ├── Equipment/
│   ├── Skills/
│   └── Buffs/
├── Characters/
│   ├── Portraits/
│   ├── FullBody/
│   ├── Models/
│   └── Skins/
├── Monsters/
├── NPCs/
├── Maps/
├── UI/
│   ├── HUD/
│   ├── Layouts/
│   ├── Textures/
│   ├── Panels/
│   ├── Buttons/
│   └── Frames/
├── Animations/
├── Effects/
├── Audio/
│   ├── BGM/
│   ├── SFX/
│   └── Voice/
└── Fonts/
```

This is a logical resource classification structure. It does not require changing the original physical paths used by Cocos/Lua.

### Resource Management

- `Resources/Baseline/` contains authorized reference resources.
- `Resources/Local/` contains additional or independently authored resources.
- `Resources/Manifests/` contains resource indexes, mappings, metadata, and dependencies.
- Expand the Asset Manifest beyond the currently packaged APK to cover the entire authorized resource library.
- Support resource lookup by template ID, resource key, name, category, and path.
- Record dimensions, file formats, checksums, revisions, and dependencies.
- Detect missing, corrupted, duplicated, incorrectly referenced, or unsupported resources.
- Do not consider opaque resources or CRC-validated files to be correctly rendered without sufficient evidence.
- Avoid unnecessary physical duplication when logical classification and manifest mappings are sufficient.
- Preserve original bytes, dimensions, quality, atlases, frames, pivots, timelines, PLIST files, CCZ files, and Lua references.

### Configurable Asset Rendering

Preserve original source images and provide configurable display behavior through shared renderers.

Support:

- Width and height.
- Scale.
- X/Y offsets.
- X/Y anchor points.
- Cropping.
- Aspect fit, fill, and stretch.
- Item and hero quality frames.
- Appropriate texture caching, lazy loading, and resource disposal.

Support display settings for different rendering contexts:

- Inventory.
- Hero Roster.
- Formation.
- Equipment.
- Character Details.
- Main Lobby.
- Battle.
- Rewards.
- Shop.

Reuse the original client Resource Manager and rendering mechanisms wherever technically appropriate.

Do not perform destructive batch resizing or overwrite original images. Generate separate image variants only when justified by specific technical requirements.

Do not mark a rendering feature as completed merely because its configuration fields exist. The corresponding renderer must actually consume and apply those settings.

## VI. DATABASE AND GAME CONFIGURATION — HIGH PRIORITY

Complete the data-driven architecture.

Clearly separate the following three components.

### 1. Game Config Database

Store static content definitions and gameplay rules, including:

- Item templates and currencies.
- Hero templates and growth curves.
- Equipment templates.
- Skills, buffs, and effects.
- Attribute rules.
- Monsters and NPCs.
- Campaigns and dungeons.
- Recruitment pools.
- Reward tables and drop tables.
- Shop catalogs.
- Missions and achievements.
- Activities and VIP rules.
- Guild, Arena, and related systems.
- Unlock conditions.
- Resource mappings.
- Catalog revisions.

### 2. Player Database

Store operational and player-owned data, including:

- Accounts and sessions.
- Character profiles.
- Wallet balances.
- Inventory stacks and lots.
- Hero instances.
- Equipment instances.
- Formation slots.
- Skill progression.
- Campaign progression.
- Battle records.
- Mission and activity progression.
- Mailboxes.
- Guild memberships.
- Arena records.
- Transaction receipts.

### 3. Server Configuration

Store operational configuration, including:

- IP addresses and ports.
- Runtime environments.
- Database paths.
- Game versions.
- Network settings.
- Logging settings.
- Deployment settings.

These lists define data responsibilities. Do not create redundant tables when existing schemas already support the required functionality.

### Data Standards

- Template IDs identify content definitions.
- Instance IDs identify individually owned entities.
- Avoid duplicating hero, item, and equipment definitions in individual player-owned records.
- Reuse the existing `content_templates` table, catalogs, and database schemas.
- Maintain one authoritative source of truth for each catalog.
- Clearly distinguish baseline, authored, and fixture content.
- Support revision management, migrations, seeds, backups, restoration, and rollback.
- Validate IDs, relationships, input data, and compatibility.
- Do not hardcode individual content definitions when shared gameplay mechanisms can be configured through data.
- Do not fabricate unverified baseline gameplay data.
- Never include test fixtures in actual release packages.

## VII. DATA-DRIVEN CONTENT CREATION SYSTEM

Complete a unified content creation workflow:
```text
Add Resource
      ↓
Define Template ID
      ↓
Define Resource Mapping
      ↓
Configure Attributes and Gameplay Rules
      ↓
Content Validator
      ↓
Content Importer
      ↓
Game Config DB + Revision
      ↓
Synchronize Client and Server
      ↓
Verify Content and Gameplay
```

Organize gameplay data by module under `Config/Gameplay/`.

Example:
```
Config/Gameplay/
├── Items/
│   ├── items.json
│   ├── effects.json
│   └── fragments.json
├── Heroes/
│   ├── heroes.json
│   ├── growth.json
│   └── evolution.json
├── Equipment/
│   ├── equipment.json
│   ├── reinforcement.json
│   └── refinement.json
├── Skills/
├── Buffs/
├── Monsters/
├── Campaign/
└── Rewards/
```

File names and data formats may be adjusted according to the actual schema.

Support JSON, CSV, or restricted SQL through the existing content import tools where appropriate.

Do not maintain multiple conflicting authoritative data sources.

The objective is to allow developers to add or modify items, heroes, equipment, and other content using already-supported gameplay mechanisms without modifying C# source code for each individual template.

When a new gameplay mechanic is required, implement reusable logic and expose it through configuration rather than hardcoding behavior for individual template IDs.

Reuse and extend existing tools:

- Content Importer.
- Content Exporter.
- Content Validator.
- Content Versioning.
- Asset Manifest.
- Resource Mapping.

Provide verified, working examples of adding:

- A new item.
- A new hero.
- A new piece of equipment.

Expand these examples as additional gameplay systems become available.

Do not introduce duplicate tools. A graphical GM Tool is not required unless it belongs to the existing task scope.

## VIII. CLIENT AND GAMEPLAY DEVELOPMENT

Continue the entire scope of task IX.5 and all remaining gameplay modules defined in `TASKS.md`.

### Client Requirements

- Maintain one primary gameplay client.
- Reuse authorized original runtime components, Lua scripts, controllers, layouts, HUD, UI, menus, animations, audio, and navigation.
- Aim for complete UI and feature coverage within the authorized baseline scope.
- Do not replace the primary client with a simplified demo or unnecessarily reconstructed interface.
- Preserve existing screens even when their backend functionality is incomplete, while clearly indicating unsupported operations.
- Do not remove screens solely because their server-side logic has not been implemented.
- Do not treat mocked widget tests or static validation as successful native Cocos acceptance testing.

### Server Requirements

Continue completing:

- Character.
- Economy.
- Inventory.
- Hero.
- Formation.
- Equipment.
- Progression.
- Recruitment.
- Attribute Calculator.
- Battle Engine.
- Campaign and Dungeon.
- All remaining applicable modules in `FEATURE_MATRIX.csv`.

The server must remain authoritative over:

- Player state.
- Asset ownership.
- Battle outcomes.
- Resource consumption.
- Transactions.
- Rewards.

Never trust client-declared gameplay results or values without server-side validation.

Complete transaction handling, idempotency, revision checks, rollback behavior, and business rule validation.

The Battle Engine must progress toward complete battle simulation, including turns, skills, buffs, damage, outcomes, and replay, using verified gameplay data.

Do not use synthetic fixtures as evidence of exact original gameplay parity.

## IX. INDEPENDENTLY DEPLOYABLE GAME PACKAGE

Complete the existing `BuildRelease` implementation and related scripts.

Target release structure:
```text
Release/<version>/
├── Server/
│   └── GameServer.Host.dll
├── Client/
│   └── Gameplay.apk
├── Config/
│   ├── Server/
│   └── Gameplay/
├── Database/
│   └── catalog.sqlite3
├── Resources/
│   └── manifest.json
├── Runtime/
│   ├── Players/
│   ├── Config/
│   ├── Logs/
│   └── Backups/
├── Scripts/
├── Tools/
├── deployment.json
├── StartServer.bat
├── StopServer.bat
├── BackupDatabase.bat
└── README.md
```

BAT files should act only as convenient launchers for the existing PowerShell implementations. Do not create a second, competing operational implementation.

Requirements:

- Build successfully from a clean workspace with all authorized dependencies supplied.
- Initialize a fresh Player Database.
- Load the Game Config Database.
- Avoid dependencies on existing player databases or temporary research files.
- Provide a documented procedure for changing IP addresses and ports consistently with the client.
- Provide a procedure for updating gameplay configuration.
- Provide a procedure for adding new content.
- Provide verified backup and restoration procedures.
- Track source commits, binaries, schemas, resources, and catalog revisions.
- Distinguish immutable files requiring checksum validation from editable configuration files.
- Do not disable integrity verification merely to permit configuration changes.
- Document the dependencies required to run the package on another machine.

If APK signing or native MSI testing has not been completed, explicitly record those limitations. Do not claim full deployment acceptance prematurely.

## XIII. FINAL ACCEPTANCE CRITERIA

Mark each requirement as completed only when sufficient supporting evidence exists.

### Architecture and Structure

- The workspace is consistent with `TARGET_STRUCTURE.md`.
- No dependencies are broken by structural changes.
- No unnecessary duplicate implementations remain.
- Source code and operational data are clearly separated.

### Assets

- Resource manifests and logical classifications are available.
- Original resources remain intact.
- Resource mappings function correctly.
- Configurable display behavior is actually used by the corresponding renderers.
- Unverified resources and limitations are explicitly documented.

### Database

- Game Config Database and Player Database are separated.
- Fresh database initialization succeeds.
- Migrations and rollback procedures are verified.
- Template and instance relationships remain consistent.
- No player data is lost.

### Content Management

- Import, export, and validation tools work correctly.
- New content using supported gameplay mechanisms can be added through resources and configuration.
- Client and server catalog revisions remain synchronized.
- Test fixtures are excluded from actual release packages.

### Gameplay

- Actual server-side business logic is implemented.
- Ownership validation and transaction handling are verified.
- Placeholders are not marked as completed features.
- Fixture-based testing is clearly distinguished from verified original gameplay behavior.

### Client

- UI and HUD are preserved within the authorized baseline scope.
- Previously working screens do not regress.
- Native Cocos testing is completed when the necessary prerequisites and permissions are available.

### Release

- The project builds from a clean workspace.
- The server operates independently with documented dependencies.
- Required configuration, database initialization, and resources are available.
- Backup and restoration procedures are verified.
- The APK and server are compatible in terms of endpoint and catalog revision.
