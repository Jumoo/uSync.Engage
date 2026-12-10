# Changelog

## [19.0.0] - 2026-12-10

First release of the 19 line, for Umbraco 19, uSync 19 and Umbraco Engage 19. Includes
everything in 17.1.1.

### Changed

- Targets `net11.0` and Umbraco 19, and depends on uSync 19 and Umbraco Engage 19.
- uSync.Engage.Complete is built against `@umbraco-cms/backoffice` 19 and
  `@jumoo/usync-publisher-assets` 19.

### Removed

- User group permissions are no longer synced by uSync.Engage. Engage 19 moved them onto
  Umbraco's user groups (as `Engage.*` permissions) and removed its own permission table, so
  they now move with the user groups. Files left in `Engage/UserGroupPermissions` from a 17
  site are ignored.

### Fixed

- Content from a 17 site that used Engage's legacy segment names
  (`umarketingsuite_ab-testing_...`) imports onto the A/B test variant. Engage 19 renamed
  those segments to `engage_ab-testing_...`.

## [17.1.1] - 2026-12-01

### Fixed

- Pushing an A/B test project with uSync.Complete didn't send its tests' goals, so a test whose
  goal wasn't on the other site yet arrived without one. The goal now goes with the test (#9).

## [17.1.0] - 2026-11-30

Now needs uSync 17.6.4 or later.

### Added

- A/B test projects and tests are synced (#6). Only their set up is synced: variants, pages,
  document types, goal and schedule. Results stay on each site.
- Each variant's content moves between sites with it. Engage names a variant's content
  segment after its numeric id, which is different on every site, so uSync files use the
  variant's key and an import maps it back (#6).
- Push and Pull for A/B test projects with uSync.Complete, from the project list in Engage.
  The project's tests go with it while "Include children" is on (#8).

### Fixed

- A variant added in Engage was missing from the export until the site restarted, and its
  content was written with the site's numeric segment (#7).
- Deleting an A/B test in Engage didn't write a delete marker, so the next import brought it
  back (#7).
- The content of an A/B test's pages wasn't exported again when Engage added or removed a
  variant's values (#7).
- A/B test variants were written in a different order on each site, so a report kept
  showing a change (#7).
- The uSync progress view showed `aBProjects` and `aBTests` instead of the A/B handler names (#7).

### Changed

- `IEngageSyncHandler.EngageItemsChangedAsync` now returns the items it exported or marked
  as deleted (#7).

## [17.0.0] - 2026-11-17

First stable release, for Umbraco 17, uSync 17.3.5+ and Umbraco Engage 17.5+.

### Fixed

- A new segment took the bottom of Engage's list on its first import instead of the sort order
  in its uSync file.
- Persona and journey step icons from Engage's own image library were lost when an item moved
  to another site, because Engage gives those images new keys on every site. Icons now carry
  the image's media path too, and are found by path when the key isn't there.
- Export results on the uSync dashboard were all grouped under "Other" instead of by Engage
  item type.

## [17.0.0-beta02] - 2026-11-16

### Added

- `uSync.Engage.Complete` package: uSync.Complete push and pull for persona groups, customer
  journeys, goals, campaign groups, segments and traffic filters, from Engage's own actions
  menus (#2).
- uSync.Complete item managers and dependency checkers for those types in `uSync.Engage`.

### Fixed

- The uSync dashboard's progress view showed raw handler names (`customerJourneys`,
  `docPerms`) for the Engage handlers.

## [17.0.0-beta01] - 2026-10-27

First beta, for Umbraco 17, uSync 17.3.5+ and Umbraco Engage 17.5+.

### Added

- Syncs Umbraco Engage persona groups, customer journeys, goals, campaign groups, segments,
  traffic filters, and document type and user group permissions.
- References between them (personas, journey steps, goals, media and document types) are written
  as keys and matched to each site's own ids on import.
- Export on save for everything Engage raises events for (all but the permissions).
