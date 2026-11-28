# LOGIN-2 reservation request to CR (via MT), 2026-10-18

Built without touching any shared file: six UX91 screens, the flow controller, the provider config and a capture class, all NEW files (listed at the end). Wiring them in needs these EXISTING files. Please reserve them for the login room, or tell me the order and the person to coordinate with. Nothing below has been edited.

| # | File (existing) | Region | Change | Who else is touching it now |
|---|---|---|---|---|
| 1 | Assets/Scripts/UI/StartupSoftLandingPresenter.cs | OnContinuePressed, lines ~270-279 | Replace the standalone AgeScreenPresenter branch with: if LoginFlow.ShouldShowWelcome(LoginProviderConfig.Offered(), ReviewBuild.IsOn, AccountLinkPrompt.IsAlreadyLinked()) then TeardownUI and LoginFlowController.Begin(gameObject, offered, new UnityAccountAuthClient(), LoginProviderConfig.TokenSource, ContinueToHome); else ContinueToHome(). The review build keeps its single Continue (the branch is skipped when ReviewBuild.IsOn). | none dirty; last commit 0e7dce31 |
| 2 | Assets/Scripts/UI/AccountLinkPrompt.cs | Build(), the provider buttons and UnavailableCopy | Offer only LoginProviderConfig.Offered(); a tap runs LoginFlowController (link, age on first account). Remove every "Account linking is not available yet." line: a provider that is not configured has no button and no text. AccountLinkConfig is superseded by LoginProviderConfig (same json file). | none dirty |
| 3 | Assets/Scripts/UI/SettingsPresenter.cs | Account card, OnLogout (~line 485-495, 814) | LOG OUT first opens LoginSignOutPresenter (confirm), then AccountSessionService.TryLogout as today; add a "LINK ACCOUNT" row only when LoginProviderConfig.Offered() is non-empty; Unlink rows for linked providers (App Store 5.1.1(v)). | **dirty in the tree right now (uncommitted edits by another seat)**: needs their commit first |
| 4 | Assets/Scripts/UI/AgeScreenPresenter.cs | whole file | Becomes unused (the age step moved into Create Account). Keep it this round; delete in a later change together with its capture. | none |
| 5 | Assets/Tests/Editor/MockProofCapture.cs | CaptureAccountModals (line ~268) | Only when AgeScreenPresenter is deleted. Not needed now. | **dirty in the tree now** |
| 6 | Assets/Resources/Config/account_link.json | whole file | New file (or existing config): {"google":false,"apple":false,"facebook":false,"email":false}. All false until the owner finishes console setup AND an SDK adapter registers a token source. | n/a |

Consequence to confirm with MT: removing the standalone age screen means a GUEST is never asked for a birth date, so AgeGate.SocialAllowed stays false for guests (chat, guild chat, DMs and friends stay closed until they create an account, where the date is asked). This matches the plan (section 5) but is a visible change for guests.

## Capture lock
artifacts/capture_lock_cr.txt names CR as the holder. The capture class Assets/Tests/Editor/MockProofCaptureLogin.cs (CaptureLoginScreens) is written and compiled but NOT RUN: please grant the capture slot, or run it. Output: artifacts/mock_login_<screen>_<hash>/login_<screen>.png for welcome_android, welcome_ios, createaccount, returning, linkprogress, signout, restricted. Compare with APPROVED_ART/SCREENS_PAINTED/Approved_2026-10-12b/UX91_LoginOnboarding_1920x1080.png (panels 1, 2, 4, 5, 6, 7; panel 3 Verify Email is Wave 2 and not built).

## New files (no reservation needed)
Assets/Scripts/UI/LoginProviderConfig.cs, LoginModalKit.cs, LoginWelcomePresenter.cs, LoginCreateAccountPresenter.cs, LoginReturningPresenter.cs, LoginLinkProgressPresenter.cs, LoginSignOutPresenter.cs, LoginRestrictedPresenter.cs, LoginFlowController.cs; Assets/Tests/Editor/MockProofCaptureLogin.cs.

## Known gaps in this change
- The mock's Returning Player medallion (painted avatar) is not drawn; the name is text.
- The mock's email field and Verify Email screen are not built (email is Wave 2).
- Apple and Google use the kit's "Third" provider plate with a letter glyph (A, G); the Facebook plate carries no glyph (logo rules open, blocker C5). Real brand glyphs need art.
- Copy is the mock's wording; ST has not approved it.
- No device test; no capture run; no test run (owner order 2026-10-06).
