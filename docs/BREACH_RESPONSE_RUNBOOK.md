# Breach response runbook (MT-45 step 2)

Status: client and process part written by CC13 (MT). The server part (detection hooks, affected-account list, forced sign-out, the notice mail) is BE-71.
This is an operating document, not legal advice: items marked VERIFY are from secondary sources and the owner confirms them on the official page (pdp.gov.my, the Play Console policy centre) before relying on them (see `docs/COMPLIANCE_NO_LAWYER_CHECKLIST_2026-10-20.md`, row 10).

## What counts

A personal data breach is any loss, theft, leak, unauthorised access or unauthorised change of player data: account ids, linked-provider ids, email, purchase and Gems records, chat, mail, guild data, save files in the cloud. A backend credential leak counts even before any player data is seen.

## Who does what

| Role | Who | Duty |
|---|---|---|
| Incident lead | owner (zihan) | decides severity, signs the notices, files with the regulator |
| Technical lead | BE room | contain (rotate keys, revoke tokens, close the hole), list affected accounts and data fields, keep the evidence |
| Client / in-app | MT room (CC13) | in-app notice, force-refresh of sessions on the client, store text changes |
| Wording | ST room | notice wording review |
| Support mailbox | owner | answers privacy@thebridged.co and support@thebridged.co |

Contacts for players: `privacy@thebridged.co`, `support@thebridged.co`, `https://thebridged.co/privacy`.

## Timeline (clock starts when we become aware)

| When | Action |
|---|---|
| T+0 to T+1 h | Whoever sees it tells the incident lead (owner) and BE. Open an incident note (what, when found, who found). Do not delete logs. |
| T+4 h | BE has contained it or says why not. Owner sets severity: low (no personal data), medium (limited data, no harm likely), high (credentials, purchase or contact data, or many players). |
| T+24 h | BE reports affected accounts, data fields and the time window. Owner decides whether notice is required. |
| **T+72 h at the latest** | If notice is required: notify the Personal Data Protection Commissioner (Malaysia) and, if EU or UK players are affected, the competent authority (the 72-hour figure is the GDPR rule and is reported for the Malaysian PDPA amendment: VERIFY). |
| Without undue delay (target T+72 h, same time as the regulator) | Tell affected players: in-app system mail plus a notice shown at the next launch, and an email where we hold one. |
| T+7 days | Post-incident review: cause, fix, what changes; update the privacy policy change log if a promise changed; update the Play Data Safety form if collection or sharing changed. |

If the data is encrypted or the risk to players is unlikely, the owner may decide not to notify players but still records the reasoning in the incident note (VERIFY the exact threshold on the official page).

## Notice content (what the regulator and players are told)

What happened, when, which data, what we did, what players should do (change passwords on linked providers, watch for phishing, contact us), and how to reach us. No speculation, no blame.

## Delivery in the app

1. **System mail** to each affected account (the existing Mail inbox, `MailInbox` route): category System, the notice text below. BE-71 sends it.
2. **Launch notice**: BE sets a per-account flag; the client shows the notice once at the next launch with an OK button and a link to `https://thebridged.co/privacy` (client work follows the BE flag, MT).
3. **Sessions**: BE revokes sessions if credentials were exposed; the client then sees a sign-in prompt, nothing more to build.

## In-app notice text

`{DATE}` is the date of discovery, `{DATA}` the data fields, both filled in by the incident lead.

**English (en)**
Security notice. On {DATE} we found that someone gained access to some of our systems. The affected data may include: {DATA}. We have stopped the access and are investigating. What you can do: be careful with unexpected messages that ask for your details, and change the password of any account you linked to the game. Questions: privacy@thebridged.co.

**日本語 (ja)**
セキュリティに関するお知らせ。{DATE}、当社のシステムの一部に第三者が不正にアクセスしたことが判明しました。影響を受けた可能性のあるデータ: {DATA}。アクセスは遮断済みで、現在調査を進めています。お願い: 個人情報を求める不審なメッセージにご注意いただき、ゲームと連携しているアカウントのパスワードを変更してください。お問い合わせ: privacy@thebridged.co

**한국어 (ko)**
보안 안내. {DATE}에 당사 시스템 일부에 제3자가 무단으로 접근한 사실을 확인했습니다. 영향을 받았을 수 있는 정보: {DATA}. 접근은 차단했으며 현재 조사 중입니다. 안내: 개인정보를 요구하는 의심스러운 메시지에 주의하시고, 게임과 연동한 계정의 비밀번호를 변경해 주세요. 문의: privacy@thebridged.co

**Português (Brasil) (pt-BR)**
Aviso de segurança. Em {DATE}, descobrimos que alguém acessou indevidamente alguns de nossos sistemas. Os dados afetados podem incluir: {DATA}. Bloqueamos o acesso e estamos investigando. O que você pode fazer: tenha cuidado com mensagens inesperadas que pedem seus dados e altere a senha de qualquer conta vinculada ao jogo. Dúvidas: privacy@thebridged.co.

**Español (Latinoamérica) (es-419)**
Aviso de seguridad. El {DATE} descubrimos que alguien accedió sin autorización a algunos de nuestros sistemas. Los datos afectados pueden incluir: {DATA}. Ya bloqueamos el acceso y estamos investigando. Qué puedes hacer: ten cuidado con mensajes inesperados que pidan tus datos y cambia la contraseña de cualquier cuenta vinculada al juego. Preguntas: privacy@thebridged.co.

**Deutsch (de)**
Sicherheitshinweis. Am {DATE} haben wir festgestellt, dass sich jemand unbefugt Zugriff auf einige unserer Systeme verschafft hat. Betroffene Daten können sein: {DATA}. Wir haben den Zugriff gestoppt und untersuchen den Vorfall. Was du tun kannst: Sei vorsichtig bei unerwarteten Nachrichten, die nach deinen Daten fragen, und ändere das Passwort jedes mit dem Spiel verknüpften Kontos. Fragen: privacy@thebridged.co.

**Bahasa Malaysia (ms)** (text from ST)
Kami akan memaklumkan Personal Data Protection Commissioner dan pengguna terjejas apabila diwajibkan oleh undang-undang [timing to confirm].

## Checklist for the incident lead

- [ ] Incident note opened, time of discovery recorded
- [ ] BE contained it (keys rotated, tokens revoked)
- [ ] Affected accounts, data fields and time window known
- [ ] Severity set; decision to notify written down with the reason
- [ ] Regulator notified within 72 h (and EU/UK authority if their players are affected)
- [ ] Players notified: system mail, launch notice, email where held
- [ ] Support mailbox staffed
- [ ] Privacy policy change log and Play Data Safety form updated if needed
- [ ] Review done within 7 days

## Open items

* BE-71: system-mail sender for affected accounts, the per-account launch-notice flag, session revocation, evidence retention.
* Owner: confirm the 72-hour and notification thresholds on pdp.gov.my (VERIFY above); name a person who answers `privacy@thebridged.co`.
