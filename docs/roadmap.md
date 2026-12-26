# Roadmap

The first goal is to replace the applications spreadsheet with a working tracker on the home server within 2–3 days. After that, each phase starts only when the previous one is used daily: the job search itself matters more than the tool.

| Phase | Essence | Duration | When to start |
| --- | --- | --- | --- |
| 0 | Manual tracker | 2–3 days | right away |
| 0.5 | Metrics, Weekly Review, master profile, PWA | ~1 week | once 3–4 weeks of applications have accumulated |
| 1 | AI via MCP + scanner without AI | ~2 weeks | after Phase 0, can be earlier than 0.5 |
| 2 | Background automation | 1–2 weeks | when manual entry becomes the bottleneck |
| 3 | Based on usage results | — | as the situation demands |

## Phase 0 — manual tracker (2–3 days)

Tasks are GitHub Issues in the [Phase 0](https://github.com/Karabaev/karajob/milestone/1) milestone. Each item carries its issue number.

**Result:** vacancies are added with the "+ Vacancy" button and moved along the board, and an application is recorded with a track and a CV version. All transitions are written to the journal. The app runs on the home server and opens from a phone via WireGuard.

### Day 1 — skeleton and data

- [x] #1 GitHub repository: a solution of the projects `Karajob.Domain`, `Karajob.Application`, `Karajob.Infrastructure`, `Karajob.Web`, `Karajob.Tests`; `.gitignore` with `.env`, `*.db`, `data/`.
- [x] #2 Entities: User, Company (slug, domains, aliases, UserCompanyNote), Project, Track, CvDocument + CvVersion, Vacancy + VacancyMatch, JobApplication, ApplicationEvent (bound to the vacancy). Time is UTC `DateTime`, money is integers, slugs and domains are lowercase.
- [x] #3 Stage transition rules in Domain (to Applied only with a track and a CV version, to Closed only with an outcome) + unit tests for them.
- [x] #4 EF Core + SQLite, the first migration, unique indexes (slug, domain, normalized vacancy URL), a `UserId` filter. A single user is created by the seed.
- [x] #5 Migrations at startup with a database backup; a `SqliteInMemory` mode with seed data for debugging.
- [x] #6, #7 Dockerfile + `docker-compose.yml` with a `/data` volume; GitHub Actions with `dotnet test`.

### Day 2 — reference data and the card

- [x] #8 Blazor (Interactive Server) + MudBlazor: a layout with a menu and a "+ Vacancy" button in the header.
- [x] #9 Companies: a list, a form (slug, name, website, domains, description, an icon from the favicon), company projects.
- [x] #10 Tracks: a form from a template (role, locations, industries, format, language, positioning, primary CV, status). Create 3 tracks:
  1. Unity Developer, PC, remote, Russian
  2. Unreal Developer, PC, remote, Russian
  3. Unity Developer, PC, remote or relocation to the EU, English
- [x] #32 Reference data for roles, languages and locations; tracks and vacancies link to them. Matching by format and location is not here, it is the Phase 2 prefilter.
- [x] #11 CV: PDF/DOCX upload, a list of versions, download. `IBrowserFile.OpenReadStream` has a default limit of ~500 KB — set `maxAllowedSize` explicitly.
- [x] #12 Vacancy card: a form (company with autocomplete and on-the-fly creation, role, link, location, format, matching tracks, notes), an event timeline.
- [x] #13 "+ Vacancy": a dialog with a single URL field (+ a note) → a card in Inbox, deduplication by URL. The company and role can be filled in later. Inbox is a separate section in the side menu: a list of cards with the buttons "→ To the board" (Targeted + tracks) and "Dismiss" (with a reason → Dismissed).

### Day 3 — board, application and rollout

- [x] #14 A kanban on `MudDropContainer`: Targeted → Preparing → Applied → Interviewing → Closed (Closed is collapsed; Inbox is not a column but a menu section, see #13). A filter by track.
- [x] #14 Every move writes an ApplicationEvent; an invalid transition is rolled back with a message.
- [x] #15 Dragging to Applied opens an "I applied" dialog: track, CV version, channel, date, cover letter text (pasted by hand). Dragging to Closed opens a dialog with the outcome.
- [ ] #16 Rollout to the home server: a fixed IP, a check from a phone via WireGuard, a daily copy of `/data` to another device. **Deferred:** daily database snapshots and the rollout instructions are ready (#40), the rollout itself and the off-server copy come later. The image is published to GHCR, and the server is deployed from it without the sources (#66).
- [x] ~~#17 Move the current applications from the spreadsheet into the tracker (by hand if there are fewer than 30; otherwise a simple CSV import).~~ No longer relevant.

### Not in Phase 0

Metrics and Weekly Review, check-ins and track decisions, master profile, profile selection screen, PWA and HTTPS, export/import, CV adaptation, any AI, calendar, sending emails. If you feel like adding something from this list along the way, write it into the backlog and move on.

### Done when

- [ ] The spreadsheet is no longer maintained: all current vacancies and applications are in the tracker.
- [ ] A vacancy can be added from a phone outside the home in a couple of clicks.
- [x] Every application is bound to a track and a CV version, and the journal has all transitions.
- [ ] Restarting the container does not lose data, and an off-server backup exists.

### Where you can get stuck

| Trap | How to avoid it |
| --- | --- |
| Render modes in Blazor (.NET 8+): the page rendered but the buttons do not react | The template `dotnet new blazor --interactivity Server --all-interactive` |
| `DbContext` in Blazor Server lives for the whole session and hits concurrent-request conflicts | `IDbContextFactory` and a short-lived context per operation |
| Drag-and-drop in MudBlazor turns out to be inconvenient | "→ next column" buttons on the card; on a phone they are more convenient anyway |
| A SQLite file in a container without a volume — the data disappears on rebuild | The connection string points to `/data`; verify by rebuilding on Day 1 |

## Phase 0.5 — when data has accumulated (~1 week)

Epic: #18. Tasks are in the [Phase 0.5](https://github.com/Karabaev/karajob/milestone/2) milestone.

**Result:** a Weekly Review is held once a week: for each active track the metrics are visible with "k of n" and an interval, and a check-in and a decision are recorded. Each family member has their own profile. A vacancy can be added from a phone via "Share" (Android) or a quick command (iPhone). The database can be exported to JSON and loaded back.

Order: block A → block B; blocks C, D, E, G are independent after #41.

### A. Profiles and settings

- [x] #41 Profile selection for the family: a selection screen → a cookie, a switcher in the header, `ICurrentUser` on the circuit, the `DbContext` factory is scoped.
- [x] #42 `SearchGoal`: a weekly applications goal, a deadline, a desired income; metric thresholds (market, conversion, minimum sample, maturation) — separate for each profile. A "Settings" screen.
- [x] #60 Platform reference data (PC, Consoles, Mobile, VR, Web): a track, a vacancy and a search goal link to several platforms.
- [x] #58 Currency reference data (by ISO code): the currency of a vacancy's salary and of the desired income is chosen from the reference data.
- [x] #59 Engine reference data: a company project has one engine, while a track, a vacancy and a search goal link to several.

### B. Metrics, decisions and Weekly Review

- [x] #43 Metrics calculation in Application: market, "k of n" conversion over matured applications + the Wilson interval, activity against the goal, a "not enough data" status.
- [x] #44 Track dashboard: criteria, "k of n" and the interval next to the percentage.
- [x] #45 Check-ins (motivation, confidence) and decisions (Continue / Expand / Disable) with a metrics snapshot; Expand starts a new period; a hint based on the decision tree.
- [x] #38 The user's time zone for displaying and entering dates (needed for week boundaries).
- [x] #46 Weekly Review screen: all active tracks, a check-in, decisions, stale applications → Ghosted, actual against the weekly goal.

### C. Master profile

- [x] #47 Master profile: Markdown with fixed sections, versions, preview, restore.

- [x] #98 Master profile access moved from the side menu to the profile dropdown (above "All profiles").
- [x] #100 Settings access moved from the side menu to the profile dropdown (after "Master profile").
- [x] #92 Links in the master profile Preview and the version dialog (`.markdown-body a`) use the theme primary color with an underline and a darker hover state.

### D. Access from a phone

- [x] #48 A personal profile token (generated, regenerated and revoked on demand in Profile Settings → API token; stored hashed, shown once) and `POST /api/inbox` with `Authorization: Bearer` for an iPhone Shortcuts quick command; Profile Settings got a vertical menu (General, API token). Instruction: `docs/iphone-shortcuts.md`.
- [x] #49 HTTPS on a reverse proxy, PWA and Web Share Target → Quick Add; responsive layout of Inbox and Quick Add: manifest, icons, service worker, `/quick-add` share target, responsive Inbox and Quick Add, deploy notes in `docs/deploy.md`. The manual Android check passed with the PWA installed from Chrome.

### E. Data transfer

- [x] #50 Export/import of the whole database: a ZIP with `database.json` (format version, schema migration, all profiles and reference data) and the CV files, Export/Import buttons on `/settings`; import replaces all existing data after a confirmation (a file database is backed up first).

### F. Localization

- [x] #62 English UI: resx localization (en by default, ru kept), reference data seeds and documentation in English.

### G. Application history

- [x] #75 Application history: every application (Applied, Interviewing, Closed) with outcome, track, CV version, channel, dates and cover letter, filters by stage/outcome and search by company or role; a closed vacancy can be reopened to Applied or Interviewing (the outcome is cleared, the application data is kept).


### G. Vacancy title

- [x] #73 Vacancy title: filled from the page behind the link (og:title / `<title>`, a plain GET without AI) when a vacancy is added, editable with a "fetch from link" button, shown on Board cards and in Inbox.
- [x] #80 Title field in the New vacancy dialog: fetched automatically when the link is entered, editable before Add; a hand-typed title is never overwritten, an empty one falls back to reading the page.
- [x] #105 Vacancy description as Markdown: the Description field is a `MarkdownField` rendered by the shared `MarkdownHtml` (raw HTML disabled, unsafe URL schemes stripped); the stored value stays plain Markdown text.
- [x] #89 Open link button next to the URL field on the vacancy card: opens the URL currently in the field in a new tab, shown only for an absolute http(s) URL.

### Company locations

- [x] #104 Company locations: a company has one or several locations from the `Location` reference data, edited on the company card and shown as chips in the companies list.

- [x] #101 Quick company creation on the vacancy page shows a toast with a link (new tab) to the company page, to fill in the rest of the card.

### CV preview

- [x] #96 CV PDF preview: a "Preview" button on PDF versions opens a dialog with the file in an `<iframe>` (the version file endpoint serves PDFs inline with `?inline=true`) and an "Open in new tab" link for phone browsers; DOCX versions keep only "Download".

### CV tags

- [x] #95 CV tags as a per-user entity: comma-separated input with autocomplete (a new tag is created on the fly), a tag directory page (`/tags`) with delete (detaches the tag from CVs) and a free hex color, colored chips in the CV list; existing tags are carried over by the `AddCvTags` migration.
- [x] #169 Apply dialog: the CV list shows only versions of the selected track's primary CV as `Name [tag chips] · date` (no file name); a track without a primary CV shows a warning and blocks submit.

### H. Branding

- [x] #82 Logo and favicon: transparent logo and icon, the favicon, the logo in the app bar instead of the text.

### I. Catalogs

- [x] #106 Time zone on a location: an optional IANA time zone, shown in the Locations table and edited in the location dialog (searchable, clearable); Serbia is seeded as `Europe/Belgrade`.
- [x] #112 Terminology: "hypothesis" is renamed to "Track" in code, UI (en/ru), the `/tracks` route, resx, tests and docs; the schema is renamed by the `RenameHypothesisToTrack` migration with data preserved.
- [x] #139 Job boards catalog: a shared reference list of job boards (name, URL, description, favicon icon) on `/job-boards` with add/edit/delete; a vacancy has an optional "Source board" (the `AddJobBoards` migration). The scanner stays in Phase 2.

- [x] #107 Track details in the To board dialog: language, platforms and work format shown as a secondary line under each track name.
- [x] #99 Profile settings page: name, color and time zone of the current profile are edited on `/profile-settings`, reached from the profile dropdown; the edit action is gone from "All profiles", and the avatar and time zone update without a reload.
- [x] #93 Open link icon button on the board card: opens the vacancy URL in a new tab for any stage, shown only for an absolute http(s) URL; the check is shared with the vacancy page via `VacancyText.OpenableUrl`.
- [x] #129 Time zone lists offered only the selected zone: the autocomplete searched by the field text (the selected zone's label), now `TimeZoneOption.Search` shows every zone in that case; startup also fails fast (`UserTime.EnsureTimeZoneDatabase`) when the host has only UTC.

### Not in Phase 0.5

Any AI and MCP, building the master profile from a CV with AI, CV adaptation and generation, the Contact entity and "Activity" goals for contacts and CV adaptations, a job board scanner (the plain job boards catalog is done, #139), calendar, public access and OAuth. If you feel like adding something from this list along the way, write it into the backlog and move on.

### Done when

- [ ] The first Weekly Review has been held on real applications, and a decision with a metrics snapshot is recorded for a track.
- [ ] For every active track the dashboard shows "k of n" and the interval, and "not enough data" until the minimum sample is reached.
- [ ] The second family member has their own profile, and profile data is not mixed.
- [ ] A vacancy is added via "Share → Karajob" on Android and a quick command on iPhone.
- [ ] Export → import into an empty database restores all data.

## Phase 1 — AI via MCP and a scanner without AI

Epic: #19. Tasks are in the [Phase 1](https://github.com/Karabaev/karajob/milestone/3) milestone. Each item carries its issue number.

**Result:** Claude Desktop/Code talks to Karajob through `/mcp` with the profile token. "Add \<url>" turns into an Inbox card with an AI badge, a matched or created company and fit scores by track. A cover letter draft is written into the card, a Weekly Review is run from chat, and an interview invitation becomes a Google Calendar event linked from the vacancy timeline. All AI work happens from Claude Desktop/Code on subscription limits; there is no LLM code in the backend. New postings with a matching title arrive into Inbox from the ATS boards of companies in the directory, with a Telegram notification.

Order: A → the rest. B, C, D, E are independent after #142; the skills in F come after the tools they call; G and H are independent of the MCP tasks.

### A. Foundation

- [x] #142 MCP endpoint: `ModelContextProtocol.AspNetCore`, Streamable HTTP at `/mcp` in the same process, authorization by the existing profile token (`ApiTokenAuthenticationHandler`), the current user from the request. Tools live in `Karajob.Web/Mcp` as thin wrappers over the application services. First tool `get_search_context` (search goal, active tracks in brief, CV list). An integration test through an MCP client; `docs/mcp.md` on connecting Claude Code and Claude Desktop.
- [x] #143 Source texts for AI: CV text extraction on upload (PdfPig for PDF, OpenXML for DOCX) stored on `CvVersion`, an `IDataPatch` for existing versions; tools `get_cv_text` and `get_master_profile`.

### B. Companies

- [x] #144 Companies via AI: tools `upsert_company` (match by slug, domains, aliases; provided values replace the stored ones; the domain is taken from the company website, not the job board) and `add_company_project`. A company created or changed by AI gets the "needs review" mark (`Company.NeedsReview`, already added in #164; shown in the list and on the card, cleared on a UI save).
- [x] #225 LinkedIn page link on a company: edited on the company card (`linkedin.com` links only), read and written by `get_company` / `upsert_company`, filled by `karajob-company-research` (the `AddCompanyLinkedInUrl` migration).

### C. Vacancies

- [x] #145 `ingest_vacancy`: a URL and/or extracted fields (company, domain, role, title, location, format, salary, description). Deduplication by URL, company upsert through the same service as above, a card in Inbox with `VacancySource.AiLink` and an "AI" badge. Returns the ID and warnings ("a similar vacancy already exists"). AI never puts cards into the working columns.
- [x] #146 Reading vacancies: `search_vacancies` (stage, track, company, text) and `get_vacancy` (description, matches, application, timeline, company with projects).
- [x] #147 Working with a vacancy: `set_match` (score + rationale per track, the matches are shown on the vacancy card), `move_vacancy` (same rules as the UI, never to Applied), `add_event`.
- [x] #148 Cover letter draft: a field on the vacancy, the `save_cover_letter_draft` tool, shown on the card and prefilled into the "I applied" dialog.
- [x] #213 Updating a vacancy: `update_vacancy` (partial update of the card fields, explicit `clearFields`; stage, scores and notes untouched) and the `karajob-vacancy-update` skill, which asks before overwriting filled fields.
- [x] #219 Company icon from the website: on save the icon declared in the page HTML is stored, with `/favicon.ico` as the fallback (the `AddCompanyIconUrl` migration).

### D. Meetings

- [x] #149 Meeting events: an `ApplicationEvent` gets meeting fields (start/end in UTC, time zone, call link, Google Calendar event ID and link). `add_event` accepts them; the timeline shows the meeting with a link to the calendar event. Claude creates the event through its Google Calendar connector and writes its ID back; the app does not talk to Google itself.

### E. Weekly Review

- [x] #150 Tools `get_track_report` (metrics for a period + the decision tree hint), `record_checkin`, `record_decision` (only with the user's own words and after confirmation).

### F. Skills

Stored in `skills/karajob-*/SKILL.md` (not `.claude/skills/`, which holds the development skills), uploaded to claude.ai as is.

- [x] #151 `karajob-ingest` (based on the career-ops evaluation mode): link → read → extract fields → `ingest_vacancy` → evaluate against the active tracks → `set_match`. Do not invent the salary range.
- [x] #152 `karajob-apply` (based on the career-ops CV mode): gap analysis vacancy vs CV and master profile, a cover letter from the track positioning and company projects → `save_cover_letter_draft`. Nothing that is absent from the master profile. Free-text cover letter instructions on a Profile settings tab, returned by `get_search_context` (the `AddCoverLetterInstructions` migration).
- [x] #153 `karajob-weekly-review`: track reports → motivation/confidence → the decision tree → check-in and decision after confirmation.
- [x] #154 `karajob-company-research`: the studio website → description, projects, the careers page URL → `upsert_company` / `add_company_project`. A read-only `get_company` tool lets the skill ask before replacing stored values.
- [ ] #155 Meetings in the skills: an invitation in chat → a Google Calendar event through the connector → `add_event` with the event ID.

### G. Bookmarklet

- [x] #156 "To tracker" bookmarklet: on an open vacancy page it opens the Karajob Quick Add window and passes the URL, title and page text (the selection, else the main content) via `postMessage` (cookie sign-in, no token in the bookmarklet, no CORS). The text goes into the vacancy description for later parsing; an existing card gets it only if its description is empty. An install link with instructions on the Profile Settings page.

### H. Scanner without AI

Collects new postings from the public ATS boards (Greenhouse, Lever, Ashby, Workable, SmartRecruiters) of companies in the directory, keeps the ones whose title matches a track and notifies in Telegram. No LLM: scoring stays in Phase 2, and until then cards from the scanner can be scored through MCP (`karajob-ingest`, `set_match`). Order: #159 → #160 → #162 → #163; #161 and #164 in parallel.

- [x] #159 ATS board on a company: provider + board slug detected from the careers page URL, editable on the company card; `ExternalId` on a vacancy for deduplication.
- [x] #160 ATS clients: `IAtsClient` in Application, one implementation per provider over the public APIs, normalized postings; tests on recorded JSON. Lever EU boards keep their region on the company (`api.eu.lever.co`); Greenhouse EU boards are served by the global API.
- [x] #161 Title filter on a track: keywords and stop words, a pure Domain matcher (case-insensitive, "A + B", word boundaries for short words).
- [x] #162 Scheduled scan into Inbox: one fetch per board, per-profile title filters of active tracks, `VacancySource.AiScan` + a match for each matched track, deduplication by `ExternalId` and URL including Dismissed, a "Scan now" button and a scan log.
- [x] #171 Job board form is URL-first like adding a vacancy: the name is fetched from the page title and stays editable.
- [x] #163 Telegram notifications: one bot (token in `.env`), a profile links its chat with a `/start` code from Profile Settings, a digest of new cards after each scan; outbound requests only.
- [x] #164 Import companies with careers pages from JSON/CSV on the companies page: matched by domain, slug or alias, only empty careers URL / ATS board filled, new companies get the "needs review" mark (built here as `Company.NeedsReview`, cleared on a UI save). `karajob-company-research` filling the careers URL goes with #154.
- [x] #188 Job board RSS feeds in the scan: an optional feed URL on a job board (RSS 2.0 / Atom), the same title filters, the job page's schema.org `JobPosting` for the company, full description and remote flag, new companies marked "needs review".
- [x] #240 Active tracks without title keywords, which the scanner skips, are named on `/scans` (a warning for the last run and a count per run), and the keywords hint says so (the `AddScanRunSkippedTracks` migration).
- [x] #241 A title keyword matches only from a word start: `Unity` no longer finds "Community", while "Unity3D" still fits.

### I. Board

- [x] #182 Board card shows the time in the current stage (relative up to 7 days, then the transition date; exact time in a tooltip) and highlights stale Applied cards in orange with the Weekly Review rule.
- [x] #187 The "Source board" field on the vacancy page is searchable by name or URL.
- [x] #229 Board layout: the title, track filter and column headers stay on screen while only the cards scroll; Applied and Interviewing cards have a Close button; every column is a drop target over its whole height.

### J. Vacancy card

- [x] #190 Description field layout: full-width Editor/Preview tabs and an expand button (the pane grows to 80% of the window height); the field and the Master profile page open on Preview.
- [x] #235 Vacancy card restyle: header with a click-to-edit title, stage, matching tracks and a Cover letter button (popup), a two-column body (link, description, note, matches, history / role, company, language, location, format, board, platforms, engines, salary), autosave of every field, Save/Cancel text editors for Description, Note and the cover letter; manual creation (`/vacancies/new`) removed.
- [x] #189 Similar vacancies: a block under History (title, role, stage, date) instead of the warning at the top, matching related roles by an optional role group edited on the Catalogs page (the `AddRoleGroup` migration); the `ingest_vacancy` warning uses the same rule.

### K. Tracks

- [x] #195 Primary role plus additional roles on a track: searchable reusable directory fields (`CatalogAutocomplete`, `CatalogMultiAutocomplete`), a vacancy fits a track by any of its roles, and the scanner takes the role named in the posting title (the `AddTrackAdditionalRoles` migration).

### L. Job boards

- [x] #203 Job boards page shows the number of tracker vacancies per board (Source board, all statuses, current profile), and a board has a "Requires paid subscription" flag with a marker in the list (the `AddJobBoardRequiresPaidSubscription` migration).

### M. Quick Add

- [x] #196 Quick Add shows an existing vacancy (title, company, stage) as soon as its link is entered: Dismissed can be returned to Inbox, Closed reopened, any other gets the typed note on its timeline; a second card for the same link cannot be added.

### N. Locations

- [x] #231 Location hierarchy: a location can be part of several others (edited in the location dialog, shown in the Locations table, cycles rejected, a parent cannot be deleted); a vacancy location fits a track when it is the track's location, inside it or contains it, and `get_search_context` returns these as `fittingLocations` (the `AddLocationParents` migration). No UI blocking and no scanner filter.

### O. Countries and pickers

- [x] #230 National flags on countries (an optional country code on a location, images from flagcdn.com; the `AddLocationCountryCode` migration), icons at the start of the job board and country fields and lists, a searchable Location field on the vacancy card, and searchable country fields with flag chips on the track, settings and company pages.
- [x] #236 Icons for engines, platforms and languages: an optional icon URL on an engine and a platform (editable on the Catalogs page, the `AddCatalogIconUrl` migration) with defaults by well-known name from the Simple Icons CDN, language flags by code, icons in the catalog lists, and chip pickers with icons for platforms and engines and autocompletes with icons for languages and the project engine.

### P. Company and track pages

- [x] #242 Company and track pages in the style of the vacancy card: every field autosaves on its own (an invalid field does not block the others), Save/Cancel text editors for the description, note and positioning, short creation pages (`/companies/new`, `/tracks/new`). An edit no longer clears "Needs review" (a "Mark as reviewed" button does), the company icon is read again only when its page changes or on request, and a track's first activation asks for confirmation.

### Q. CI

- [x] #246 Faster tests: the migrations are applied once per test run and every test gets its own copy of the migrated in-memory database, so the CI test job stays far from its timeout.

### R. Settings page

- [x] #249 Settings page in the style of the company and track pages: every field autosaves on its own (an invalid field does not block the others), Save/Cancel text editors for the must-have conditions and industries, a searchable role, a two-column layout. Income and currency are saved only as a pair, with a hint while one is missing.

### Not in Phase 1

`ILlmClient` and the `claude -p` worker, parsing a link with a button from the UI, CV adaptation with a button, LLM scoring of scanned postings, location and format filters in the scanner, hh.ru, the Contact entity, native Google Calendar sync from the app, a remote MCP connector with OAuth, form auto-filling, interview preparation. If you feel like adding something from this list along the way, write it into the backlog and move on.

### Done when

- [ ] Claude Code and Claude Desktop are connected to `/mcp` with a profile token, and the data of different profiles is not mixed.
- [ ] "Add \<url>" in chat creates an Inbox card with an AI badge, a matched or created company and scores by track.
- [ ] A cover letter draft written by `karajob-apply` is on the card and lands in the "I applied" dialog.
- [x] A Weekly Review has been run through `karajob-weekly-review`, and the check-in and decision were recorded after confirmation.
- [ ] An interview invitation became a Google Calendar event linked from the vacancy timeline.
- [ ] A LinkedIn vacancy has been added with the bookmarklet together with its page text.
- [ ] A new Unity posting at a scanned studio appeared in Inbox matched to its track, and a Telegram message about it arrived.

## Phase 2 — background automation

Epic: #20.

`ILlmClient` + a worker on `claude -p`, parsing a link right from the UI, CV adaptation with a button. LLM scoring of scanned postings by tracks (the scanner without AI is in Phase 1), location and format filters, hh.ru and job boards without RSS; a career-ops sidecar if its providers are needed. The Contact entity, native meeting sync with Google Calendar.

## Phase 3 — based on usage results

Epic: #21.

Assisted form filling in the browser (the `apply` mode from career-ops, stopping before Submit), a remote MCP connector with OAuth, interview preparation, rejection analysis.
