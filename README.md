# uSync.Engage

[![uSync.Engage versions](https://releases.jumoo.co.uk/badges/versions/uSync.Engage.svg)](https://releases.jumoo.co.uk/package.html?name=uSync.Engage)
[![uSync.Engage downloads](https://releases.jumoo.co.uk/badges/downloads/uSync.Engage.svg)](https://www.nuget.org/packages/uSync.Engage)

uSync for [Umbraco Engage](https://umbraco.com/products/add-ons/engage/). Engage keeps its
settings in its own database tables, so they don't move between sites with the rest of your
Umbraco settings. uSync.Engage writes them to disk as uSync files, and imports them on
another site.

## What is synced

| Engage setting | uSync folder |
|---|---|
| Persona groups and their personas | `Engage/PersonaGroups` |
| Customer journeys and their steps | `Engage/CustomerJourneys` |
| Goals, with their persona and journey scoring | `Engage/Goals` |
| Campaign groups, their campaigns and scoring | `Engage/CampaignGroups` |
| Segments and their rules | `Engage/Segments` |
| Traffic filters | `Engage/TrafficFilters` |
| Document type permissions | `Engage/DocumentTypePermissions` |
| A/B test projects | `Engage/AbTestProjects` |
| A/B tests: variants, pages, document types, goal and schedule | `Engage/AbTests` |

Engage refers to personas, journey steps, goals, media and document types by numeric id,
and those ids are different on every site. uSync.Engage writes keys in their place, and
looks up this site's ids when it imports. The default customer journey Engage installs on
every site is matched by name.

Engage 19 keeps user group permissions on Umbraco's own user groups, as permissions like
`Engage.Analytics.Read`, so they move with the user groups, not with uSync.Engage.

### What isn't synced

- Analytics, visitor profiles, reporting data and anything else Engage collects.
- A/B test results: visitors, pageviews, the winner, and when a test was completed or
  stopped. An import keeps what the site already has for these.
- Applied personalizations and content scoring. Like A/B test variants, their content is
  stored under segments named after Engage's numeric ids, and they don't have a segment
  mapper yet.
- Referral groups, which point at pages from Engage's analytics data.
- Engage's `appsettings` configuration, which is already in your files.

### A/B test variant content

Engage stores each variant's content under a segment named after the variant's numeric id
(`engage_ab-testing_8`), which is different on every site. uSync.Engage writes it with the
variant's key instead (`engage_ab-testing_key_{key}`) and maps it back to this site's id when
the content is imported. Content is imported before A/B tests, so the first time a test
comes to a site its content arrives before its variants. The A/B test import then moves those
values onto the new variants and republishes the page if it was published with nothing
waiting.

## Export on save

Engage tells uSync.Engage when personas, journeys, goals, campaign groups, segments,
traffic filters or A/B tests are saved or deleted, so with uSync's `ExportOnSave` turned on
these files stay up to date. When an A/B test changes, the content of its pages is exported
again too, because Engage adds and removes the variants' content without saving the page.
Engage doesn't raise events for permission changes or A/B test projects, so permissions are
only written by a full export, and projects by a full export or when a test is saved.

## Installing

```
dotnet add package uSync.Engage
```

Requires Umbraco 19, uSync 19 and Umbraco Engage 19. The handlers are in the
`Engage` group and run after all of the core uSync handlers.

## Push and pull with uSync.Complete

```
dotnet add package uSync.Engage.Complete
```

With uSync.Complete installed, this adds Push and Pull
to the actions menu of persona groups, customer journeys, goals, campaign groups, segments,
traffic filters and A/B test projects in Engage. Document type permissions
have no actions menu in Engage, so they still move with a full sync.

A/B tests have no actions menu either. They're the children of their project, so pushing or
pulling a project with "Include children" on (the default) sends its tests too.

An A/B test's goal goes with it. Apart from that and a project's tests, each item is sent on its own. Anything it refers to
(personas, journey steps, goals, content) needs to be on the other site already, or be pushed first.

## Notes

- Engage saves through its own database connection, outside Umbraco's transaction, so a
  failed uSync import can't roll back the Engage changes that were already made.
- Deleting a goal in Engage only marks it as deleted. Importing it again brings it back.
  Campaign groups work the same way.
- Engage needs SQL Server, so the test site in this repo uses SQL Server LocalDB.

## Licence

MPL-2.0
