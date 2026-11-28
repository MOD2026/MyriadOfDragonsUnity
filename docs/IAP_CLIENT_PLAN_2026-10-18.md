# IAP CLIENT plan (MT room, 2026-10-18)

Companion to BE's docs/IAP_PLAN_2026-10-18.md (server, catalog, ceiling). This note is the client half. Nothing here adds a package, defines a symbol or touches a console. NOT VERIFIED means not checked against the installed SDK, a deployed server or a device.

## 1. Flow (the client never grants)
store sheet -> ledger entry written (AwaitingServer, BEFORE the server is asked) -> server ValidateAndGrantPurchase -> only when the server accepts (Validated or AlreadyCommitted): confirm (consume/acknowledge) with the store, mark the entry Granted, tell the screens the wallet may have changed. A refused receipt (Invalid, Refunded, Revoked, PURCHASE_LIMIT_REACHED) is marked Rejected and NOT confirmed (the store refunds an unacknowledged purchase after its own deadline). An unreachable server leaves the entry AwaitingServer: it is replayed at the next start and on Restore (crash recovery). Pending payments (parental approval) are held by the store; the finished transaction arrives later and takes the same path.
Checks before the store sheet opens: age (PurchaseGate: unanswered or under 13 = no), once-per-account bundle, local rolling-ceiling pre-check ($49.99 in 30 days from the ledger; the server still decides).

## 2. Code (Assets/Scripts/Purchasing)
PurchaseModels (catalog mirror, IStorePurchaseProvider, IPurchaseServerGateway), PurchaseLedger (purchase_ledger.json), PurchaseService (the flow), StoreProviders (FakeStoreProvider, DisabledStoreProvider, FakePurchaseServerGateway, UnityPurchaseServerGateway), UnityIapProvider (#if MOD_STORE_IAP), PurchaseServices (composition root). Gems tab: ShopGemsPresenter buy/restore handlers and the state strip call the service.
Server call: Cloud Code module "Monetization", function ValidateAndGrantPurchase (PROPOSED by BE, not registered). Request {RequestId, Store, ProductId, ProviderTransactionId, ReceiptPayload}; answer {state, errorCode, grantApplied}; state names = IapAuthorityState.

## 3. What FR must add (FR, not this room)
1. Package: com.unity.purchasing, version 5.x (Unity IAP v5). Exact version: pick the latest 5.x that the Package Manager offers for Unity 6000.5 and that supports Google Play Billing Library 7 or newer. NOT VERIFIED which 5.x is current.
2. Scripting define MOD_STORE_IAP in the Android RELEASE build only (Player Settings > Scripting Define Symbols or the build script), never in the review/DEMO build.
3. Assembly references: add "Unity.Purchasing" to Assets/Scripts/MyriadOfDragons.Runtime.asmdef (the #if code needs it).
4. Make UnityIapProvider compile: its v5 member names were written from memory and never compiled. Adjust to the installed API (StoreController, PendingOrder, ConfirmPurchase, RestoreTransactions, FetchProducts).
5. Android build: Unity IAP adds the Google Play Billing library and the com.android.vending.BILLING permission through its own manifest; verify in the built AAB. Select Google Play as the store in the IAP settings. The AAB size cost of the package is NOT VERIFIED (current AAB is already over 200 MB).
6. Play Console (owner): create the 7 in-app products with these exact ids (gems_150, gems_750, gems_1500, gems_3000, gems_7500 as consumables; monthly_gem_ledger as a subscription; first_muster_bundle as a non-consumable per BE: once per account), a merchant profile, licence-test accounts, and upload a signed build to a testing track (purchases do not work in a sideloaded debug APK).
7. BE must deploy the Monetization module function and the Google service account (BE plan, owner).

## 4. Known gaps
- Wallet refresh: after a granted purchase the server holds the grant; how the client reads the new Gems balance (Cloud Save read, a returned balance, a refresh call) is NOT defined in the contract. The review build adds the Gems locally; a real build raises PurchaseServices.WalletMayHaveChanged and nothing refreshes yet.
- Subscription (monthly_gem_ledger) renewal, expiry, refund and chargeback handling: the client has the purchase path only; BE reconciles refunds. Restore for subscriptions is NOT VERIFIED.
- Age: "AgeRequired" shows a message; routing the player to the date-of-birth step from the Gems tab is not wired.
- Odds disclosure, refund and restore copy: owner/legal; the Gems tab odds panel exists (WH).
- Price display: the store's localised price replaces the dollar fallback once the store answers; layout with long currency strings was not checked.
- No real-device or sandbox purchase was made.
