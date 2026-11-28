using MyriadOfDragons.Save;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public partial class CollectionPresenter
    {
        private GameObject _cardSkillPanel;
        private CardSkillPanelAdapter _cardSkillAdapter;
        private Text _cardSkillStatus, _cardSkillResult, _cardSkillXp, _cardSkillName, _cardSkillDesc, _cardSkillPips;
        private Image _cardSkillIcon, _cardSkillTrainIcon, _cardSkillXpIcon;
        private float _cardSkillUpgradeDisabledUntil;
        private Button _cardSkillUpgrade, _cardSkillTrain;

        private void BuildCardSkillPanel(Transform parent)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.CardSkillsEnabled) return;
            _cardSkillPanel = new GameObject("CardSkillPanel", typeof(RectTransform), typeof(Image)); _cardSkillPanel.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)_cardSkillPanel.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(18f, -756f); r.sizeDelta = new Vector2(635f, 150f); // separate skill band below evolution requirements
            Image bg = _cardSkillPanel.GetComponent<Image>(); bg.color = new Color(0.025f, 0.04f, 0.08f, 0.97f); bg.raycastTarget = false;
            Font font = BodyFont.Regular();
            _cardSkillName = SkillText("Skill", new Vector2(58f, -2f), new Vector2(555f, 28f), 22, font);
            _cardSkillIcon = SkillIcon(new Vector2(12f, -2f), new Vector2(38f, 38f));
            _cardSkillDesc = SkillText(string.Empty, new Vector2(12f, -30f), new Vector2(610f, 28f), 18, font); _cardSkillDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardSkillPips = SkillText(string.Empty, new Vector2(12f, -60f), new Vector2(280f, 28f), 18, font);
            _cardSkillXp = SkillText(string.Empty, new Vector2(300f, -60f), new Vector2(290f, 28f), 18, font);
            _cardSkillXpIcon = SkillIcon(new Vector2(598f, -64f), new Vector2(20f, 20f));
            _cardSkillStatus = SkillText(string.Empty, new Vector2(12f, -88f), new Vector2(610f, 28f), 18, font);
            _cardSkillUpgrade = SkillButton(StringTable.T("collectionpresenter.skill_upgrade", "UPGRADE"), new Vector2(12f, -112f), new Vector2(220f, 38f), font, true); _cardSkillUpgrade.onClick.AddListener(UpgradeSelectedSkill);
            _cardSkillTrain = SkillButton(StringTable.T("collectionpresenter.skill_train", "TRAIN"), new Vector2(244f, -112f), new Vector2(220f, 38f), font, false); _cardSkillTrain.onClick.AddListener(TrainSelectedCard); _cardSkillTrainIcon = SkillIcon(new Vector2(470f, -121f), new Vector2(20f, 20f));
            _cardSkillResult = SkillText(string.Empty, new Vector2(494f, -112f), new Vector2(130f, 38f), 18, font);
        }

        private Text SkillText(string value, Vector2 pos, Vector2 size, int fontSize, Font font)
        { GameObject go = new GameObject("SkillText", typeof(RectTransform), typeof(Text)); go.transform.SetParent(_cardSkillPanel.transform, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Text t = go.GetComponent<Text>(); t.text = value; t.font = font; t.fontSize = fontSize; t.color = Color.white; t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = fontSize; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t; }
        private Button SkillButton(string value, Vector2 pos, Vector2 size, Font font, bool gold)
        { GameObject go = new GameObject(value, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(_cardSkillPanel.transform, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Image i = go.GetComponent<Image>(); Sprite kit = DeckShellKit.TabSlotSprite(gold); i.sprite = kit; i.type = kit != null ? Image.Type.Sliced : Image.Type.Simple; i.color = kit != null ? Color.white : new Color(0.35f, 0.22f, 0.06f); Button b = go.GetComponent<Button>(); b.targetGraphic = i; { ColorBlock cb = b.colors; cb.disabledColor = new Color(0.66f, 0.64f, 0.62f, 1f); b.colors = cb; } Text t = SkillText(value, Vector2.zero, size, 19, font); t.transform.SetParent(go.transform, false); t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero; t.alignment = TextAnchor.MiddleCenter; t.color = gold ? new Color(1f, 0.9f, 0.55f, 1f) : new Color(0.93f, 0.92f, 0.9f, 1f); t.fontStyle = FontStyle.Bold; return b; }

        private void RefreshCardSkillPanel(string cardId)
        {
            if (_cardSkillPanel == null || !MyriadOfDragons.Metagame.ReleaseFlags.CardSkillsEnabled) return;
            _cardSkillAdapter = new CardSkillPanelAdapter(SaveManager.SaveData); CardSkillPanelView v = _cardSkillAdapter.GetView(cardId);
            string archetype = CardSkillCatalog.ArchetypeOf(cardId); _cardSkillName.text = StringTable.T(v.SkillNameKey, SkillNameDefault(archetype)); string value = v.SkillLevel.ToString(); _cardSkillDesc.text = StringTable.T(v.SkillDescriptionKey, SkillDescDefault(archetype)).Replace("{value}", CardSkillCatalog.Scalar(archetype, v.SkillLevel).ToString()); _cardSkillXp.text = StringTable.F("collectionpresenter.card_lv_xp", "CARD LV {0}  XP {1}/{2}", v.CardLevel, v.XpIntoLevel, v.XpToNext); _cardSkillPips.text = StringTable.F("collectionpresenter.skill_pips", "SKILL  {0}{1}", new string('●', v.SkillLevel), new string('○', 5 - v.SkillLevel));
            ApplyIcon(_cardSkillIcon, SkillResearchIconMappings.ArchetypeIconName(archetype)); ApplyIcon(_cardSkillTrainIcon, "Training_Action"); ApplyIcon(_cardSkillXpIcon, "Badge_XP", "UI/BattlePass3DV1/pieces/");
            bool hasArchetype = !string.IsNullOrEmpty(archetype);
            if (!hasArchetype)
            {   // CARDFIX: a card outside the upgradable-skill catalog still has its class skill: show those words instead of an empty "Skill unavailable" box, and hide the upgrade controls that cannot apply
                Card cardDef = null; try { cardDef = CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(cardId) : null; } catch (System.Exception) { }
                string classSkill = CardSkillCopy.Describe(cardDef);
                _cardSkillName.text = StringTable.T("collectionpresenter.skill_heading", "Skill");
                _cardSkillDesc.text = string.IsNullOrEmpty(classSkill) ? StringTable.T("collectionpresenter.skill_none", "No special skill.") : classSkill;
                _cardSkillPips.text = string.Empty; _cardSkillStatus.text = string.Empty;
            }
            _cardSkillUpgrade.gameObject.SetActive(hasArchetype);
            if (!hasArchetype) { _cardSkillTrain.GetComponentInChildren<Text>().text = StringTable.F("collectionpresenter.skill_train_btn", "TRAIN  {0}G / +{1} XP", v.TrainingGold, v.TrainingXp); _cardSkillTrain.interactable = v.CanTrain; return; }
            _cardSkillStatus.text = !v.SkillUnlocked ? StringTable.T("card.skill_locked", "Skill locked: reach card level {n}").Replace("{n}", v.UnlockCardLevel.ToString()).Replace("{0}", v.UnlockCardLevel.ToString()) : v.CanUpgrade ? StringTable.T("collectionpresenter.skill_ready", "READY") : v.CannotUpgradeReason;
            _cardSkillUpgrade.GetComponentInChildren<Text>().text = StringTable.F("collectionpresenter.skill_upgrade_btn", "UPGRADE  {0} GOLD", v.NextUpgradeGold); _cardSkillUpgrade.interactable = Time.unscaledTime >= _cardSkillUpgradeDisabledUntil && v.SkillUnlocked && v.CanUpgrade;
            _cardSkillTrain.GetComponentInChildren<Text>().text = StringTable.F("collectionpresenter.skill_train_btn", "TRAIN  {0}G / +{1} XP", v.TrainingGold, v.TrainingXp); _cardSkillTrain.interactable = v.CanTrain;
        }
        // CARDFIX: English defaults per archetype (the same words as en.json) so the Skill box is never an empty "Skill unavailable" when the string table has not loaded the skill.* keys
        private static string SkillNameDefault(string archetype)
        {
            switch (archetype)
            {
                case "HexSparkDamage": return "Hexspark";
                case "ShieldDiscipline": return "Shield Discipline";
                case "BattleMend": return "Battle Mend";
                case "StrategistDraw": return "Reinforcement Reserve";
                case "PerfectBackDraw": return "Backline Charge";
                case "AshRebirth": return "Ashen Rebirth";
                default: return string.IsNullOrEmpty(archetype) ? "Skill" : System.Text.RegularExpressions.Regex.Replace(archetype, "(?<=[a-z])(?=[A-Z])", " ");
            }
        }
        private static string SkillDescDefault(string archetype)
        {
            switch (archetype)
            {
                case "HexSparkDamage": return "Deals {value} damage to the enemy in its lane each Clash after the first.";
                case "ShieldDiscipline": return "Takes {value} less damage each Clash after the first.";
                case "BattleMend": return "Heals the most wounded ally in its lane by {value} each Clash after the first.";
                case "StrategistDraw": return "Gains {value} Resource at every open reinforcement window.";
                case "AshRebirth": return "Heals itself for {value} HP each Clash while below 50% HP (up to 4 times per battle).";
                case "PerfectBackDraw": return "While this card lives in the Back lane, your side gains 2 Resource, once per battle.";
                default: return "Skill strength {value}.";
            }
        }
        private void UpgradeSelectedSkill()
        {
            if (_selectedCard == null || _cardSkillAdapter == null || Time.unscaledTime < _cardSkillUpgradeDisabledUntil) return;
            _cardSkillUpgradeDisabledUntil = Time.unscaledTime + 0.5f;
            CardSkillUpgradeResult result = _cardSkillAdapter.UpgradeSkill(_selectedCard.CardId, CardProgressionService.PrisonDiscountPercent);
            _cardSkillResult.text = result.Applied ? StringTable.T("collectionpresenter.skill_upgraded", "UPGRADED") : result.SaveFailed ? StringTable.T("collectionpresenter.save_failed", "Save failed") : result.Disabled ? StringTable.T("collectionpresenter.disabled", "Disabled") : result.Reason.ToString();
            RefreshCardSkillPanel(_selectedCard.CardId); Invoke(nameof(RefreshSkillAfterDebounce), 0.5f);
        }
        private void TrainSelectedCard()
        {
            if (_selectedCard == null || _cardSkillAdapter == null) return;
            CardTrainResult result = _cardSkillAdapter.TrainCard(_selectedCard.CardId);
            _cardSkillResult.text = result.Applied ? StringTable.F("collectionpresenter.skill_trained", "TRAINED +{0} XP", result.Xp) : result.SaveFailed ? StringTable.T("collectionpresenter.save_failed", "Save failed") : result.Disabled ? StringTable.T("collectionpresenter.disabled", "Disabled") : result.Reason.ToString();
            RefreshCardSkillPanel(_selectedCard.CardId);
        }
        private void RefreshSkillAfterDebounce() { if (_selectedCard != null) RefreshCardSkillPanel(_selectedCard.CardId); }

        private Image SkillIcon(Vector2 pos, Vector2 size)
        { GameObject go = new GameObject("SkillIcon", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_cardSkillPanel.transform, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Image image = go.GetComponent<Image>(); image.preserveAspect = true; image.raycastTarget = false; image.enabled = false; return image; }
        private static void ApplyIcon(Image image, string name, string folder = "UI/SkillResearchIcons/")
        { if (image == null) return; Sprite sprite = string.IsNullOrEmpty(name) ? null : Resources.Load<Sprite>(folder + name); image.sprite = sprite; image.enabled = sprite != null; }
    }
}
