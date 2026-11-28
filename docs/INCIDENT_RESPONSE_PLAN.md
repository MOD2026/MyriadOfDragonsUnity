# Incident response plan

This is an operational template, not legal advice. Names and contacts remain placeholders.

1. **Detect.** Record the alert, report, provider notice, suspicious access, crash/telemetry anomaly, or player complaint. Preserve timestamps, affected service, account identifiers needed for investigation, and the reporter. Do not copy passwords, payment secrets, or access tokens into the incident record.
2. **Assess.** The incident lead (`[NAME/ROLE]`) creates an incident ID and asks the security/engineering lead (`[NAME/ROLE]`) to determine what data, people, jurisdictions, systems, and time window are affected. Contain access, rotate credentials through the secret owner, and preserve evidence without altering production data unnecessarily.
3. **Decide.** The privacy owner (`[NAME/ROLE]`) decides whether the event is a personal-data breach and whether notification is required, with engineering and the owner providing facts. Legal counsel, if engaged, reviews the decision. Do not invent a deadline: check the current Singapore PDPC and Malaysia PDPC requirements at the time of the incident.
4. **Notify.** If required, notify the Singapore PDPC and/or Malaysia PDPC using their current reporting channels and current deadline rules. Notify affected players with plain language: what happened, what data, dates, actions taken, what the player should do, and a support contact. Do not promise a conclusion before facts are verified.
5. **Record.** Keep the incident ID, timeline, decision, evidence inventory, affected data categories, notifications, recipients, containment actions, and approvals in the incident register (`[SYSTEM/PATH]`). Record why notification was or was not made.
6. **Recover and learn.** Restore service safely, validate access controls and deletion/retention behavior, run a post-mortem within `[OWNER-SET PERIOD]`, assign corrective actions and due dates, and verify closure with the owner/privacy lead.

Escalation contacts: incident lead `[NAME/ROLE]`; privacy lead `[NAME/ROLE]`; engineering lead `[NAME/ROLE]`; support lead `[NAME/ROLE]`; owner `[NAME/ROLE]`. Current regulator contacts and deadlines must be rechecked before launch and on every incident.
