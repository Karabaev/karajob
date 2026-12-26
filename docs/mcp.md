# MCP: connecting Claude to Karajob

Karajob serves an MCP server at `/mcp` (Streamable HTTP, stateless) in the same process as the UI and the REST API. Claude Code and Claude Desktop call its tools to read your tracker data and add to it; the tools are thin wrappers over the same services the UI uses.

## 1. Get a token

The MCP endpoint uses the same profile API token as `POST /api/inbox` (see [iphone-shortcuts.md](iphone-shortcuts.md#1-get-a-token)): profile menu → **Profile settings** → **API token** → **Generate**, copy the `kj_…` value.

The token decides whose data Claude sees: every tool works only with the data of the profile that owns the token. Give each family member's Claude its own profile token. Without a token, or with a wrong or revoked one, `/mcp` answers `401`. The token is an address, not strong protection: keep the app on the home network (or behind WireGuard).

## 2. Claude Code

```powershell
claude mcp add --transport http karajob http://<karajob-host>:<port>/mcp --header "Authorization: Bearer kj_..."
```

Add `--scope user` to make it available in every project. Check with `claude mcp list` (the server shows as connected) and `/mcp` inside a session (lists the tools).

## 3. Claude Desktop

Claude Desktop's local config starts stdio servers, so the HTTP endpoint is bridged with [`mcp-remote`](https://www.npmjs.com/package/mcp-remote) (needs Node.js). Edit `claude_desktop_config.json` (Settings → Developer → Edit Config):

```json
{
  "mcpServers": {
    "karajob": {
      "command": "npx",
      "args": [
        "-y",
        "mcp-remote",
        "http://<karajob-host>:<port>/mcp",
        "--transport",
        "http-only",
        "--allow-http",
        "--header",
        "Authorization:${KARAJOB_AUTH}"
      ],
      "env": {
        "KARAJOB_AUTH": "Bearer kj_..."
      }
    }
  }
}
```

`--allow-http` is needed because the app is served over plain HTTP on the home network. The header has no space after `:` and the value sits in `env`, because Claude Desktop on Windows does not escape spaces inside `args`. Restart Claude Desktop after editing.

## Tools

| Tool | What it returns |
| --- | --- |
| `get_search_context` | The search goal, the active tracks (status Active or Expanded) in brief: id, name, role (the primary one), additional roles, locations, `fittingLocations` (a vacancy location fits the track or the goal when it is in this list: the listed locations, everything inside them and everything that contains them), work formats, language, positioning, primary CV; the CV list with versions (newest first); and `coverLetterInstructions`, your free-text cover letter preferences from **Profile settings** → **Cover letter** (`null` when not set). Call it first in any scenario. |
| `get_cv_text` | The plain text of a CV version, by a version id or by a CV id (the CV's newest version): CV id and name, version id, file name, upload time, and the text. The text is extracted on upload (PDF, DOCX); it is `null` when no text could be extracted, such as from a scanned PDF or an unreadable file. |
| `get_master_profile` | The current master profile Markdown with its version id and save time; `exists` is `false` when the profile has none yet. |
| `get_company` | Looks a company up by name, slug, website, domains or aliases, matching it the same way `upsert_company` does, and changes nothing. `exists` is `false` when there is none; otherwise `company` holds the stored fields, the projects, your note about it and the blacklist flag. |
| `upsert_company` | Finds a company (by slug, domain, name or alias) or creates it. A provided value replaces the stored one (a list is replaced whole), an omitted or empty one is kept. Locations are directory names; the LinkedIn page must be a `linkedin.com` link; job board and ATS hosts never become the company's website or domain. Returns the slug, whether the company was created, updated or unchanged, and warnings about values that were not saved. A name shared with a company on another website is an error until the slug says which one is meant. |
| `add_company_project` | Adds a project (name, status, engine, genre, URL) to a company by its slug. A project with the same name is updated, not duplicated. |
| `ingest_vacancy` | Adds a vacancy to the Inbox from its link and the fields read from the posting (title, company name and website, role, location, work format, language, salary, description), marked as added by AI. Never puts a card on the board. A link that already exists returns the existing id with `alreadyExisted`, and nothing is created. The company is matched as in `upsert_company` or created; an existing company is never changed, and a company error only leaves the card without a company; role, location, language and currency must match the directory. Warnings name unsaved values, a newly created company that needs review, and similar vacancies (same company, same role or a role of the same group, within 30 days). |
| `update_vacancy` | Changes the fields of an existing vacancy by id, at any stage: link, title, company, role, location, work format, language, salary, description, job board, platforms, engines. An omitted or blank value is kept; `clearFields` empties fields. `platforms` and `engines` replace the whole list; `salaryMin` or `salaryMax` replaces the whole salary and needs the currency. A value that does not match the directory is kept as it was and named in the warnings. The company is matched or created as in `ingest_vacancy`. An invalid or duplicate link, a role that does not fit a matched track, clearing the link, or a field both set and cleared is refused, and nothing is saved. Returns the changed fields with old and new values, and the warnings. Stage, scores, cover letter draft and notes are not touched, and no timeline event is written. |
| `search_vacancies` | The profile's vacancies in brief, newest first: id, link, title, company, role, stage, source, matched tracks with scores, discovery, last stage change and application dates, outcome. Optional filters, combined: stage, track id, company (part of the name, slug or alias), text (part of the title, role or company name). Without a stage it covers all of them, including Closed and Dismissed. Returns at most `limit` items (50 by default, up to 200) and the `total` number of matches. |
| `get_vacancy` | The full card by id: fields with directory names, description, notes, the cover letter draft, matches with scores and rationales, the application (track, CV version, channel, cover letter, outcome), the timeline (newest first), and the company with its projects, your note about it and the blacklist flag. Another profile's vacancy is "not found". |
| `set_match` | Records how well a vacancy fits a track: score 0–100 and a rationale, marked as given by AI. A repeated call for the same vacancy and track replaces both; a vacancy not yet matched to the track gets the match (`created`). Disabled tracks and tracks whose role does not fit the vacancy are refused. The matches are shown on the vacancy card. |
| `move_vacancy` | Moves a vacancy to another stage by the same rules as the app and writes a timeline event. Moving to Applied is refused: that is the "I applied" dialog in the app. `dismissReason` is required for Dismissed, `outcome` for Closed; from Inbox or Dismissed to Targeted the existing track matches are used unless `trackIds` is given. Closed can be reopened to Interviewing. |
| `add_event` | Adds a timeline event to a vacancy: Screening, TechInterview, TestTask (the vacancy must have an application) or Note, with an optional UTC date (default now) and note. Stage changes, Rejected and Offer come from `move_vacancy`. |
| `save_cover_letter_draft` | Saves the cover letter draft on a vacancy (any stage). It **replaces** an existing draft and returns `replacedExisting`, so ask the user before overwriting; blank text clears it. The draft is shown and editable on the vacancy card and prefilled into the "I applied" dialog; the application keeps its own copy. |
| `get_track_report` | The Weekly Review report with the dashboard's numbers: weekly applications against the goal and, per track, the current period's market and conversion (k of n with the interval, "not enough data" on a small sample), well-being, the decision tree hint, the latest check-in and decision; plus the draft tracks. Without `trackId`, all active tracks; with it, that track whatever its status. |
| `record_checkin` | The weekly check-in (motivation and confidence 1–5, note, optional day) on an active track. One per week: a repeat replaces the scores (`updatedExisting`), an omitted note keeps the stored one. Only with your own words, after you confirm. |
| `record_decision` | Continue, Expand (requires what changed; starts a new period) or Disable (requires a reason; can activate a draft track) on an active track, saved with a metrics snapshot. Only your decision, after you confirm. |

Companies are shared by all profiles. A company created or changed by these tools is marked **needs review** until it is saved in the UI.

## Skills

Tools give Claude capabilities, a skill gives it the procedure. They live in [`skills/`](../skills) and need the MCP server connected as above.

| Skill | What it does |
| --- | --- |
| `karajob-ingest` | A vacancy link or pasted posting → a card in Inbox with a score and a rationale for each fitting track. |
| `karajob-vacancy-update` | A tracked vacancy → its empty fields filled from the posting and wrong or outdated ones corrected. It asks before overwriting or clearing anything already filled in, and offers to score it again. |
| `karajob-weekly-review` | The Weekly Review in chat: track reports → your motivation and confidence → the decision tree → the check-in and decision, recorded after you confirm. |
| `karajob-apply` | A vacancy → a gap analysis against your CV and master profile in the chat, and a cover letter following your cover letter instructions, shown in the chat and saved as a draft on the card only after you confirm it. It uses only facts from the master profile (from the CV if there is no master profile). |
| `karajob-company-research` | A studio website or name → a company in the directory with a description, locations, the careers page and projects, marked for review. It asks before replacing anything already stored. |

**Claude Code**: copy the skill folders into your user skills (run from the repository root):

```powershell
New-Item -ItemType Directory -Force "$HOME\.claude\skills" | Out-Null
```

```powershell
Copy-Item -Recurse -Force skills\karajob-* "$HOME\.claude\skills\"
```

**claude.ai and Claude Desktop**: zip each skill folder and upload the archives in the Skills settings:

```powershell
tar -a -cf karajob-ingest.zip -C skills karajob-ingest
```

```powershell
tar -a -cf karajob-vacancy-update.zip -C skills karajob-vacancy-update
```

```powershell
tar -a -cf karajob-weekly-review.zip -C skills karajob-weekly-review
```

```powershell
tar -a -cf karajob-apply.zip -C skills karajob-apply
```

```powershell
tar -a -cf karajob-company-research.zip -C skills karajob-company-research
```

Copy or upload a skill again after it changes.

## Check from a terminal

Windows PowerShell 5.1 (inner quotes escaped for the native argument parser):

```powershell
curl.exe -X POST http://<karajob-host>:<port>/mcp -H "Authorization: Bearer kj_..." -H "Content-Type: application/json" -H "Accept: application/json, text/event-stream" -d '{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}'
```

PowerShell 7.3+ and bash pass the JSON as written:

```powershell
curl.exe -X POST http://<karajob-host>:<port>/mcp -H "Authorization: Bearer kj_..." -H "Content-Type: application/json" -H "Accept: application/json, text/event-stream" -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

Without a token, or with a wrong or revoked one, the answer is `401`.
