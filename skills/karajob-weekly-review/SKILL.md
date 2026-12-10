---
name: karajob-weekly-review
description: "Runs the Karajob Weekly Review: reports each active search track's metrics, collects the weekly check-in (motivation and confidence), walks the decision tree and records the check-in and the decision once the user confirms. Use when the user asks for a weekly review, a check-in, how their job search or tracks are going, or whether to continue, expand or drop a track, in any language."
---

# Karajob: Weekly Review

Once a week the user looks at how each search track is doing, says how it feels, and decides whether to keep it. You bring the numbers and ask the questions. The scores and the decisions are theirs.

The work happens through the Karajob MCP tools. If they are not available, say that the Karajob MCP server is not connected and stop.

Talk in the language the user writes in.

## 1. Get the report

Call `get_track_report` without a track id: it covers every active track at once. If there are no active tracks, say so and stop.

## 2. Show where things stand

Start with the week as a whole: applications sent against the weekly goal.

Then, for each track, briefly:

- **Market**: vacancies found this week against the threshold.
- **Conversion**: always as "k of n" with the percentage and the interval. While the data is insufficient, say "not enough data yet", never that the track does not work.
- **Well-being**: the latest average and its trend. The report gives them in tenths (35 means 3.5).
- **Last decision**: what and when, if there is one.

Leave the decision hint for step 5: it changes with this week's check-in, and the user's scores should not be steered by it.

## 3. Ask for the check-in

For each track ask for motivation and confidence, both from 1 (lowest) to 5, and an optional note.

Never guess, infer or fill in a score, not even from how the user sounds. A track the user skips gets no check-in. If the track already has a check-in this week, show it and ask whether to replace it.

## 4. Record the check-in

Show what you are about to record (track, motivation, confidence, note) and wait for a yes. Several tracks can be confirmed together.

Then call `record_checkin` for each. The note is the user's own words, not your summary. Omit it if they gave none.

## 5. Decide

Call `get_track_report` again, so the hint includes the check-in just recorded.

Go through the tracks one at a time. Explain the hint with the numbers behind it, then:

| Hint | What to do |
| --- | --- |
| `NotEnoughData` | Say it is too early to judge and move on. Record a decision only if the user asks for one. |
| `Continue` | Propose to continue. |
| `Expand` | The market is too narrow. Propose to expand, and ask what exactly gets widened (industries, locations, work formats). The CV stays the same. |
| `ReviseCv` | The market is fine but replies are rare. Suggest changing the CV or positioning first. Disabling makes sense only if that was already tried and failed. Record nothing unless the user decides. |
| `Disable` | Well-being has stayed low, so the track may not be a personal fit. Propose to disable it. If another track is in the drafts list, offer to activate it instead. |

The hint is advice. The user may decide against it, and you record what they decided.

If a decision was already recorded this week, say so and do not add another one unless the user asks: every call adds a new entry.

## 6. Record the decision

Show what you are about to record and wait for an explicit yes. Then call `record_decision`:

- `Continue`: a reason is optional.
- `Expand`: `changes` is required, what the user said they are widening. It starts a new metrics period. It does not edit the track, so remind the user to change the track in the app.
- `Disable`: a reason is required, in the user's words. Pass `activateDraftId` only if they chose a draft to activate.

If the user has not given a required reason or changes, ask. Do not write it for them.

If the result's `activeStatus` warns that fewer than 2 or more than 3 tracks are active, tell the user.

## 7. Wrap up

Keep it short:

- What was recorded: check-ins and decisions per track.
- What the user said they would change.
- A reminder to open the Weekly Review screen in the app and look at the stale applications: some of them may need to be marked Ghosted.
