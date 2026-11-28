# Feedback entry audit (CR-602 / P602 item 3), by code reading

| Where | Result |
|---|---|
| Settings | YES. HELP section: row `Btn_SendFeedback` ("SEND FEEDBACK", key `settings.send_feedback`) calls `FeedbackLink.OpenForm()`: URL from `Resources/Config/feedback_url.json` (a form URL is configured), with app version, device model, OS, language and a salted player hash appended by `FeedbackLink.Build`; `ExternalLink.Open` shows the offline toast when there is no connection. The row is hidden when the URL is empty. Beside it: COPY DIAGNOSTICS and CONTACT SUPPORT (`OpenHelpLink("support")`). |
| Result | NO. `SettingsPresenter` is the only caller of `FeedbackLink` (grep of `Assets/Scripts`). The result overlay has Retry / Next stage / Campaign map and nothing else. |

## Gaps
1. No feedback entry on the Result screen, the moment testers hit a problem. Proposed (not built, it must not become a second action in the Result row): a small tertiary "FEEDBACK" text link at the lower left of the result panel, 88 px hit area, calling the same `FeedbackLink.OpenForm()`. Needs a go-ahead because the Result is meant to carry one clear next action.
2. Three taps from Home (menu, HELP, SEND FEEDBACK); no entry from Home or Battle.
3. `OpenForm` returns silently when the URL is empty or invalid (the row is hidden then, so a player cannot reach that state; a caller other than Settings would hit it).
4. After the form is opened there is no in-app acknowledgement on return (no "Thanks" toast).
5. The form URL is a third-party Google Form: it needs a privacy line in the Terms (owner / legal), not a code change.
