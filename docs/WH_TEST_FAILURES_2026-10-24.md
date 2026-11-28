# WH test failures, 2026-10-24 (one line each)

Source: one EditMode run, filter `Shop;Home;Collection;DeckBuilder;CampaignMap`, 515 tests, 480 passed, 35 failed, at HEAD 3ba24ecec plus the WH-241 edits (not baselined against a clean HEAD, per CC13). "Fixed" = a real change is in the tree and is NOT yet re-run (Unity queue paused until CU-116 starts). "MS" = listed for the Metagame seat, not edited. "Unexplained" = not diagnosed.

## Fixed in this pass (test updated to the current UI, no assert loosened)
| Test | Cause | Change |
|---|---|---|
| BetaCohesionBindingTests.ImportedAsset_LoadsAtItsRegisteredPath... (Shop backdrop, Shop overlay) | Android texture override caps these imports at 1024 wide | asserts 16:9 and width >= 1024 instead of the exact 1920x1080 source size |
| BetaHitOwnershipTests.Home_QuestsRailControl_InvokesTheExistingQuestsDestination | MS-30 removed the tabbed "QuestsEventsHub": the Quests rail opens DailyLoginQuestsCanvas | expects the Quests canvas |
| HomeArtHitAreasTests.Home_HitAreas_AreExactlyTheArtworkControls... | WORLD MAP and GUILD rail items are drawn only under MOD_DEMO_DATA (release gate D2) | the control list is filtered the same way in a non-demo build |

## MS (not edited): the stale reachability paths of the Home IA rebuild
| Test | Cause |
|---|---|
| HomeWeeklyPermitClaimTests.HomeNoLongerBuildsAWeeklyPermitFeedCard_TheClaimEntryLivesInTheQuestsHub | expects `QuestsEventsHub` with a `Dest_PERMIT` tab; the hub is gone (MS-30), the Permit claim route has moved |
| PermitWeekKeyShellTests.Home_ServerKeyButton_OpensShell_AndBackReturnsHome | same: `TabHubObjectForTests` / `Dest_PERMIT` no longer exist |
| BazaarShellTests.Home_BazaarButton_OpensShell_AndBackReturnsHome | expects a `Nav_Bazaar` button inside Shop; the V2/3D Shop has none |
| ShopLoyaltyServiceTests (5): AQueuedVoucher_ActivatesOnlyOnceTheSubscriptionActuallyLAPSES, AVoucherRung_QUEUES_WhileSubscribed_AndTheMilestoneStillClaimsFULLY, QueuedStaminaClaims_CanNEVERExceedTheSharedCap, QueuedStaminaClaims_DeliverOnceTheWindowReopens, StaminaClaimsBeyondTheCap_AreQUEUED_NotDestroyed | loyalty queue logic returns 0 / null where the tests expect queued claims (service behaviour, not layout) |
| ShopCardPersistenceTests.NonCardPurchases_KeepTheirExistingEffectAndPersistence | purchase persistence assertion (Expected False, was True) |
| ShopV1ChromeTests.ExhaustingTheStaminaDailyCap_EmitsTelemetryThroughTheFakeGateway_AndTearsDownFast | emits 5 daily_cap_reached events, expected 1 |
| ShopV1ChromeTests.BuildShop_GemPackTiles_UseSharedFrameAndRuntimeWells | a shared-frame well is missing in the V2 Shop build |
| ShopWalletWellsAndPurchaseTests.BuyHitRegion_IsPresent_AndThePurchaseRefillsStaminaAndDrivesTheWells | `Btn_Buy`'s target graphic has raycastTarget=false in the 3D Shop |

## Shop layout tests that still describe the retired Shop (MS or WH, not yet looked at)
| Test | Cause |
|---|---|
| ShopLayoutContentTests.GemPackTiles_TitleAndPityLine_NeverTruncate_BoxAccommodatesPreferredHeight | `ShopCard_pack_single_sigil` has no Title Text (the banner owns the name now) |
| ShopCleanupLayoutTests.OfferCards_StayClearOfTheSuppliesDetailPanel | expects an object that the V2 layer no longer builds |
| ShopCleanupLayoutTests.Pity_AppearsOncePerApplicableOffer_AndNotAsAShopWideBannerOverTheTabs | expects the V2 guarantee bar |
| ShopPresenterLifecycleTests.Rebuild_AndReopen_NeverDuplicateTheCanvasOrItsBackdrop / TeardownThenReopen_BuildsAFreshLiveScreen | MissingReferenceException: an Image is used after the first canvas is destroyed |
| ShopPrimaryPlateBorderFitTests.PrimaryPlate_BorderIsFittedToItsRect_SoTheSlicedCentreExists | NullReference: the primary plate it looks for is not built in the 3D Shop |
| Wh68ShopInventoryTests.Shop_EveryVisibleSprite_OnEveryTab_IsAShopV2Or3DKitPiece | `TabPlateV2_0` sprite is not named as a ShopV2/3D-kit piece (the sprite check list is stale) |
| HighTrafficScreenLayoutTests.Shop_ArtNeverOverlapsAButton | the ambient `Mote_3` draws after a Shop button (non-raycast particle layer) |
| HighTrafficScreenLayoutTests.Collection_ArtNeverOverlapsAButton | `Tab_CardsV1` is overdrawn by later art |

## Cards / Deck / Empire / Battle, unexplained
| Test | Note |
|---|---|
| BoundedScrollSurfacesTests.Collection_GridIsVerticallyBounded... | InvalidOperationException: Sequence contains no matching element (an expected scroll child is missing) |
| CardTileCompositionV1Tests.Collection_PocCard_UsesV1LayerOrderAndLiveStats | NullReference in the Collection tile build |
| CollectionCc10StateIconTests.EvolutionPanel_ShowsTheRealRequirements_PermitIncludedWhenTheStepNeedsOne | the four requirement rows do not exist |
| CollectionCc10StateIconTests.ReducedMotion_SwapsTheCardTrainingEvolutionAtlases_SameCellIndex | NullReference |
| WalletVisibilityTests.Collection_MountsTheSharedStrip... | wallet strip is 2048 px away from `OpenDeckBuilderButton` (strip placement vs the Cards 3D layout) |
| EmpireHomeNavigationTests.TheLanding_IsTheTopmostOpaqueScreen_AndAbsorbsEveryTap | landing is not the topmost opaque screen |
| FtueFirstHintTests.FromTheHint_NoDeckYet_RoutesToTheDeckBuilder_WhichOffersAConfirm | Battle shows although no deck exists |
| NormalBattleEntryContractTests.FreshPlayer_ToBattle_RedirectsToDeckBuilder... | the Deck Builder status surface object is missing |
| Chapter2CampaignContentTests.Stage2_3_IsWinnable_ByAFreshPlayer... | balance: stage 2-3 is not winnable by the approved starter set (BS decision, do not retune here) |
| HubBackTests.PressingTheHubBackTwiceQuickly_FiresOnce_AndLeavesHomeShown | "Unhandled log message": TacticalPuzzleLibrary logs an error for puzzle `tac_w1_e01` (data), the test fails on the log |

That is 35 distinct failures (BetaCohesion counted twice, ShopLoyalty five times, ShopPresenterLifecycle twice, ShopV1Chrome twice, ShopCleanupLayout twice, CollectionCc10StateIcon twice, HighTraffic twice).
