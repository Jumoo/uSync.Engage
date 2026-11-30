# uSync.Engage

uSync for Umbraco Engage. Writes Engage's settings to disk as uSync files and imports
them on another site:

- persona groups and personas
- customer journeys and steps
- goals, with their scoring
- campaign groups, campaigns and their scoring
- segments and their rules
- traffic filters
- document type and user group permissions
- A/B test projects and tests (their set up, not their results), and the content of each
  variant, mapped between sites

References between them (personas, journey steps, goals, media, document types, content) are
written as keys and matched to the ids on each site when imported.

Analytics and visitor data, A/B test results, applied personalizations and content scoring
are not synced.

Requires Umbraco 17, uSync 17.6.4 or later and Umbraco Engage 17.5 or later.

https://github.com/Jumoo/uSync.Engage
