# IAP client status (MT-43 step 4)

## Confirmed in code

`Purchasing/PurchaseService.ProcessAsync` (`PurchaseService.cs`, called from `BuyAsync`, the deferred-purchase event, `RestoreAsync` and `RecoverAsync`):

* writes the ledger entry (`AwaitingServer`, with its own request id) **before** asking the server;
* calls `IPurchaseServerGateway.ValidateAndGrantAsync(requestId, transaction)` once per transaction; a transaction already `Granted` or `Rejected` is never sent again;
* grants nothing itself: the grant is the server's; on `Validated` it marks the entry `Granted` and confirms with the store;
* keeps the same request id while the server cannot be reached (state stays `AwaitingServer`, `RecoverAsync` asks again);
* maps server states `Refunded`/`Revoked` to a refund (wallet debt is handled by `GemsWallet`) and `Invalid` to a rejected entry.

Tests: `IapServerVerificationTests` (once per transaction, no double grant, recovery, invalid receipt), `PurchaseServiceTests`, `ShopGemsScreenTests`.

The live gateway is `UnityPurchaseServerGateway`: module `Monetization`, function `ValidateAndGrantPurchase` (constants `Module` and `Function`), behind `ReleaseFlags.ModuleEnabled(Wallet)`.

## Missing until BE-67 item 4 lands

1. **The route is not in `docs/REALM_CLIENT_ROUTES.md`.** The module and function names are the BE plan's PROPOSED names. When BE lists the route, conform `UnityPurchaseServerGateway.Module/Function` (two constants) and the request envelope.
2. **Request body casing.** The gateway sends PascalCase keys (`RequestId`, `Store`, `ProductId`, `ProviderTransactionId`, `Receipt...`); every Realm route uses camelCase inside `{ request: { ... } }`. Match whatever BE-67 documents.
3. **Reply shape.** The client reads `state`, `errorCode`, `grantApplied`. BE needs to confirm these and the state names (`Validated`, `AlreadyCommitted`, `Refunded`, `Revoked`, `Invalid`, `OverLimit`).
4. **Receipt payload per store.** Google Play: purchase token and signature fields; what the server expects in `Receipt` is not specified.
5. **Server-side:** the function deployed, refund and revoke notifications (Play real-time developer notifications) feeding the wallet debt, subscription renewals for the monthly Gem ledger.
6. **Build side (FR):** the Unity IAP package with `MOD_STORE_IAP` (`UnityIapProvider`), `release_flags.json` `wallet` and `store_iap` set to true. Until then a real build offers no purchase (the fake store is for review builds).
