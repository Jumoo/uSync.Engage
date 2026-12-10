# CLAUDE.md

Guidance for Claude Code when working in this repository.

## What this is

`uSync.Engage` bridges [uSync](https://github.com/KevinJump/uSync) and Umbraco Engage. It
serializes Engage's settings (persona groups, customer journeys, goals, campaign groups,
segments, traffic filters, document type permissions, A/B tests) to uSync files and
imports them back. It is modelled on uSync.Forms and uSync.Umbraco.Commerce.

This is `v19/main`: Umbraco 19, `net11.0`, Engage 19, uSync 19. `v17/main` is the LTS line,
where work is written; it merges forward into here (v18 was skipped, this package was LTS
only until 19).

Engage 19 differences from 17, from decompiling 19.0.0:
- **User group permissions are gone from Engage.** `IUserGroupPermissionRepository` and
  `UserGroupPermission` were removed; a migration moved them onto Umbraco user groups as
  `Engage.*` permission verbs, which travel with the user groups (uSync.Complete). So there's
  no user group permission handler here.
- **Segment names are constants.** `IAbTestingSegmentNameProvider` and the
  `UseLegacySegmentNames` option are gone: `SegmentNames.AbTestVariantPrefix` is always
  `engage_ab-testing_`, and Engage's `RenameLegacySegmentNames` migration renames old
  `umarketingsuite_` rows. `AbTestSegmentMapper` still reads the key form on the legacy
  prefix, for files from a 17 site that used it.
- **Composers split** into Common, Data, Infrastructure and Web.
  `uSyncEngageComposer` composes after `UmbracoEngageWebComposer`.
- `AbTestVariant` has a parameterless constructor.
- uSync 19 has its own Synchronisation section (`/umbraco/section/sync`), not a Settings
  dashboard.

## Commands

```bash
dotnet build src/uSync.Engage/uSync.Engage.csproj -c Release
```

```bash
dotnet pack src/uSync.Engage/uSync.Engage.csproj -c Release
```

```bash
dotnet pack src/uSync.Engage.Complete/uSync.Engage.Complete.csproj -c Release
```

Build and pack the **projects**, not the solution, as CI does. `uSync.Engage` has no client
build: the localization file under `wwwroot/App_Plugins/uSync.Engage` is static, and the
manifest is built in code (`uSyncEngageManifestReader`). `uSync.Engage.Complete` builds its
`Client` folder with npm from an MSBuild target, so node has to be on PATH. There are no
automated tests; behaviour is checked against `test/uSync.Engage.Site`.

## uSync.Engage.Complete (push and pull)

Modelled on `uSync.Forms.Complete`. The Complete package is only the client: `publisher-push`
and `publisher-pull` entity actions for Engage's backoffice entity types. The server side
lives in `uSync.Engage`, and only uSync.Complete loads it:

- `Sync/`: `ISyncItemManager`s that turn an entity's unique into a uSync item. Engage's
  backoffice uses the item's **key** as its unique (its detail endpoints take a `Guid`).
- `Dependencies/`: `ISyncDependencyChecker`s. Publisher sends only what these return, so
  without them a push sends nothing. Each returns the item itself, plus, when the flags have
  `IncludeDependencies` (as uSync.Forms does), the Engage items it can't import without
  (`GetReferencedItems`). Only A/B tests have any so far: their goal, since Engage won't save a
  test without one.

Engage's entity types match our UDI types except journeys (`engage-customer-journey-group`
in Engage, `engage-journey-group` here), so that item manager answers to both, and Engage's
name is registered as a UDI type too: Publisher's push/pull condition hides the menu items for
any entity type that doesn't parse as a UDI. Permissions have no entity actions in Engage, so
they can't be pushed.

A/B test projects get Push/Pull from the actions menu on Engage's project list (the only
`umb-entity-actions-bundle` in its A/B screens). A/B tests have no actions menu: the test
editor is a plain `umb-workspace-editor` without the `action-menu` slot, and the list views
have no row actions. So tests travel as the project's **children**:
`AbTestProjectSyncItemManager.GetDescendantsAsync` returns them, and Publisher's "Include
children" switch (on by default) decides. Don't put children in a dependency checker:
Publisher strips `IncludeChildren` before calling checkers and expands children through the
item manager.

Publisher caches dependencies on disk (`umbraco/Data/TEMP/uSync/cache`) and only clears
them for Umbraco content and media changes, so after changing a checker, delete that folder
on the test site or the old dependencies keep coming back.

A user signed in before uSync.Complete was installed doesn't get its Push/Pull permissions
(and so no menu items) until they sign in again.

Tested on 17 with a source/target pair (`C:\Source\Testing\v17\uSyncEngage.Test.v17`, LocalDB,
uSync.Complete 17.7.2):
- push of every type, and pull of a persona group, with persona, goal and journey step ids
  remapped on the other site;
- push and pull of an A/B test project, with "Include children" both on and off.

**Engage refuses to start on SQLite**, so the test site uses SQL Server LocalDB
(`uSyncEngageSite19`, port 44319, so it can run beside the 17 site). Create the database before the first run, Umbraco won't on LocalDB.

If the site fails at boot with error 4060 and then "Cannot create file '...mdf' because it
already exists", it's reaching a LocalDB server that doesn't have the database attached.
Force-stopping the site can leave an orphaned `sqlservr.exe` answering to the same
`MSSQLLocalDB` name as the real one. Run `sqllocaldb info MSSQLLocalDB` to get the real pipe,
then either point the connection string at `np:\\.\pipe\LOCALDB#xxxx\tsql\query` or stop
LocalDB and the stray process.

## Engage has no public CRUD API in its docs

Everything here goes through Engage's own public repositories and services
(`IPersonaGroupRepository`, `ICustomerJourneyGroupRepository`, `IGoalService`,
`ISegmentRepository`, `ICampaignGroupRepository`, `ITrafficFilterService`,
`IDocumentTypePermissionRepository`), found by
decompiling 17.5.0 and checked again on 19.0.0. They aren't documented, so check them again on every Engage upgrade.
Things learned doing that:

- **Children are matched by numeric id, not key.** Saving a persona group, journey, segment
  or campaign group removes any child whose id isn't in the list (often with its scoring
  data). Serializers always copy this site's ids onto the children before saving.
- **Keys are unique and soft deletes keep them.** Inserting with a key that a deleted row
  still holds throws. Campaign groups are never hard deleted, so
  `CampaignGroupSerializer.RestoreDeletedGroup` un-deletes the row first. Goals are only
  ever marked invalid, and `GetById` still returns them, so an import revives them.
- **Repositories don't write new ids back.** Re-read by key after a save. Engage resets its
  caches through the local cache refresher, which Umbraco delivers synchronously.
- **Goal scores are upserted and never deleted.** A score that's gone from the file is set
  to 0 / unlocked, which is Engage's own 'removed'.
- **References are numeric ids** in goal and campaign scoring, segment rule config JSON
  (`Persona`, `CustomerJourney`, `Goal` rules), persona/step icons (media, when >= 1000) and
  document type permissions. `EngageReferenceMapper` swaps them for keys. Pageview goals and
  visited-pages rules already use content keys.
- **Engage's icon library has new keys on every site.** It creates `Engage/Persona/...` and
  `Engage/Customer Journey/...` media on install, same names and ids, different keys. Icons are
  written as the media key with a `Path` attribute, and import falls back to the path.
  `PersonalizationGroupSerializerBase.CleanseNode` compares icons by the media they resolve to
  here, otherwise a path match would show as a change on every report.
- **Engage writes on its own SQL connection**, not in Umbraco's scope.

## Export on save

Engage raises its own events (`Umbraco.Engage.Infrastructure.Events`), not Umbraco
notifications, and most carry no payload. `EngageEventBridge` registers with
`SystemEventService` once the site has started, and on each event the matching handler
re-exports all of its items (there are only ever a few) and writes delete markers for
anything missing since its last snapshot (`EngageSyncHandlerBase.EngageItemsChangedAsync`).

`SystemEventService.Register` replays the last event of each type raised since startup,
so the bridge ignores events while it registers. Permissions raise no events at all.

## Import order

Priorities are in `EngageConstants.Priorities`, in a band at `USYNC_RESERVED_UPPER + 100`,
after all core handlers and uSync.Forms. Personas and journeys come first because goals,
campaign groups and segments refer to them.

## A/B tests

Projects and tests (`IAbTestProjectRepository`, `IAbTestRepository`) sync their set up only.
Results (winner, completed/stopped, visitor and pageview data) are kept from the target site.
Variants, pages and content types are matched by **key** in `DbAbTestRepository.SaveSubObjects`,
but updated by row id, so the serializer copies this site's ids on. Removing a variant or test
makes Engage delete that variant's segment values from the test's pages.

`IAbTestRepository.GetAll()` answers from Engage's cache (`CachedAbTestRepository`). It is only
refreshed when a test is saved, so a variant added with `ab-test-variant/create` is missing
from it, and tests with no pages aren't in it at all. Use `AbTestReader` (`IDbAbTestRepository`
plus `IAbTestMapper`, or `IAbTestVariantRepository` by id) for anything that lists tests or
variants. `GetById` reads the database and is fine.

Engage raises no event when a test is deleted (`AbTestDeleteHandler` just calls
`IAbTestRepository.Delete`). `NotifyingAbTestRepository` wraps Engage's registration of that
service and raises `AbTestDeleteNotifier.Deleted`, which the bridge treats like a save. The
variant DELETE endpoint raises nothing either, but Engage's UI never calls it: it removes
variants by saving the test. After any A/B change the bridge also re-exports the content of
the tests' pages, because Engage adds and removes variant values in SQL without saving the content.

Each variant's content segment is `engage_ab-testing_{variantId}` (numeric, per site).
`AbTestSegmentMapper` is a uSync core `ISyncSegmentMapper` (uSync 17.6.4+ and 19) that writes it as
`engage_ab-testing_key_{variantKey}` in content files and maps it back on import. The `key_`
marker matters: Engage reads segments with `prefix + \d+`, which a guid starting with digits
would match. Content imports before A/B tests, so a first sync leaves values on the key form;
`AbTestSerializer` calls `MoveKeyedValues` after saving, which copies them onto the variant's
segment, saves (and republishes if it was published with nothing pending), then removes the
key-form rows with Engage's `IPropertyDataRepository.DeleteSegmentData`. Setting them to null
instead leaves an empty row that exports as a duplicate value.

## Not synced (yet)

Applied personalizations and content scoring: their content variants are named after
Engage's numeric ids (`engage_personalization_{id}`), which differ per site.
Referral groups point at analytics data.

## Lock files

Regenerate `packages.lock.json` with `--source https://api.nuget.org/v3/index.json`. A local
feed with locally built packages at the same version gives hashes that fail CI's
`--locked-mode` restore (NU1403).
