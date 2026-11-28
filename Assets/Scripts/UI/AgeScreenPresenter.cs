using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>UNUSED since LOGIN-3 (2026-10-19): the Landing no longer shows this standalone screen (owner 2026-10-13; MT-3). The date of birth is asked inside
    /// <see cref="LoginCreateAccountPresenter"/>, only when a provider is chosen; guests are never asked. Kept for its capture until the harness is retired.
    /// MS-53 (UX83_AgeScreen): the neutral age screen shown once, before Home, until it is answered. Two empty fields (month, year of birth), no default, no hint of the
    /// threshold; CONTINUE stays disabled until the date is plausible. Only the band is stored (see <see cref="AgeGate"/>). Copy is minimal and functional.</summary>
    public sealed class AgeScreenPresenter : MonoBehaviour
    {
        public const string CanvasName = "AgeScreenCanvas";
        public static string TitleCopy => StringTable.T("agescreenpresenter.how_old_are_you", "How old are you?");
        public static string BodyCopy => StringTable.T("agescreenpresenter.to_continue_enter_your_birth_month_a", "To continue, enter your birth month and year. This helps us provide an appropriate experience.");
        public static string ErrorCopy => StringTable.T("agescreenpresenter.enter_a_valid_date", "Enter a valid date.");

        private GameObject _canvasObj;
        private InputField _month, _year;
        private Button _continue;
        private Action _onDone;
        private Text _error;

        public GameObject CanvasObjectForTests => _canvasObj;

        public static AgeScreenPresenter Show(GameObject host, Action onDone)
        {
            var p = host.AddComponent<AgeScreenPresenter>();
            p._onDone = onDone;
            p.Build();
            return p;
        }

        private void Build()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 150;
            CinzelScreenSkin.Attach(_canvasObj);

            Image bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.rectTransform);
            bg.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            DeckShellKit.BindBackdrop(bg);

            // CR-211 (9) / UX83_AgeScreen on the LoginOnboarding3DV1 kit: the framed panel, the title and body, the two fields (the age gate reads a birth month and year), CONTINUE
            Transform r = _canvasObj.transform;
            const float fx = 440f, fy = 40f, fw = 1040f, fh = 1000f;
            Login3D.Frame(r, "AgePanel", fx, fy, fw, fh);
            Rect c = Login3D.Usable(fx, fy, fw, fh);
            Login3D.Label(r, "Title", TitleCopy, c.x, c.y, c.width, 54f, 36, Login3D.Gold, true);
            Login3D.Rule(r, "TitleRule", c.x + c.width * 0.3f, c.y + 54f, c.width * 0.4f);
            Login3D.Label(r, "Body", BodyCopy, c.x, c.y + 68f, c.width, 96f, 22, Login3D.Ivory, false);
            Login3D.Label(r, "MonthLabel", StringTable.T("agescreenpresenter.month", "Month"), c.x + 8f, c.y + 172f, 220f, 30f, 22, Login3D.Dim, false, TextAnchor.MiddleLeft);
            Login3D.Label(r, "YearLabel", StringTable.T("agescreenpresenter.year", "Year"), c.x + 296f, c.y + 172f, 220f, 30f, 22, Login3D.Dim, false, TextAnchor.MiddleLeft);
            _month = Login3D.Field(r, "MonthField", StringTable.T("agescreenpresenter.mm", "MM"), c.x, c.y + 204f, 260f, 2, InputField.ContentType.IntegerNumber);
            _year = Login3D.Field(r, "YearField", StringTable.T("agescreenpresenter.yyyy", "YYYY"), c.x + 288f, c.y + 204f, 260f, 4, InputField.ContentType.IntegerNumber);
            _month.onValueChanged.AddListener(_ => Refresh());
            _year.onValueChanged.AddListener(_ => Refresh());
            _error = Login3D.Label(r, "Error", string.Empty, c.x, c.y + 276f, c.width, 36f, 22, Login3D.Red, false);
            _continue = Login3D.Primary(r, "Btn_Continue", StringTable.T("agescreenpresenter.continue", "CONTINUE"), c.x + 70f, c.y + 316f, c.width - 140f, Submit, false);
            Refresh();
        }

        private bool TryRead(out int month, out int year)
        {
            month = year = 0;
            return int.TryParse(_month.text, out month) && int.TryParse(_year.text, out year) && AgeGate.AgeFor(month, year, AgeGate.TrustedNowUtc()) >= 0;
        }

        private void Refresh()
        {
            bool ok = TryRead(out _, out _);
            Login3D.SetEnabled(_continue, ok);
            // the error shows only once both fields are filled and the date is not plausible
            if (_error != null) _error.text = !ok && _month.text.Length > 0 && _year.text.Length == 4 ? ErrorCopy : string.Empty;
        }

        private void Submit()
        {
            if (!TryRead(out int month, out int year)) return;
            if (!AgeGate.TryAnswer(month, year, AgeGate.TrustedNowUtc())) return;
            Action done = _onDone;
            if (_canvasObj != null) { _canvasObj.SetActive(false); if (Application.isPlaying) Destroy(_canvasObj); else DestroyImmediate(_canvasObj); _canvasObj = null; }
            Destroy(this);
            done?.Invoke();
        }
    }
}
