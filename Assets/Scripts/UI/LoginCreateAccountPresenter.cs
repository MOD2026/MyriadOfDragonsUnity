using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 2 "Create Account", the date-of-birth step. The age gate lives HERE, inside account creation, not on a screen of its own (owner 2026-10-13). Two empty fields
    /// (birth month, birth year: no default, no hint of the threshold), the Terms and Privacy checkbox, and CREATE ACCOUNT, enabled only for a plausible date with the box ticked. The band is stored
    /// by <see cref="AgeGate"/> (never the date). The email field of the mock is NOT built: email login is Wave 2 (docs/LOGIN_PLAN_2026-10-18.md section 2).</summary>
    public sealed class LoginCreateAccountPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginCreateAccountCanvas";
        public static string TitleCopy => StringTable.T("logincreateaccountpresenter.create_account", "CREATE ACCOUNT");
        public static string SubtitleCopy => StringTable.T("logincreateaccountpresenter.tell_us_a_little_about_yourself", "TELL US A LITTLE ABOUT YOURSELF");
        public static string DobLabel => StringTable.T("logincreateaccountpresenter.date_of_birth", "DATE OF BIRTH");
        public static string TermsLabel => StringTable.T("logincreateaccountpresenter.i_agree_to_the_terms_of_service_and", "I agree to the Terms of Service and Privacy Policy.");
        public static string ErrorCopy => StringTable.T("logincreateaccountpresenter.please_enter_a_valid_date", "Please enter a valid date.");
        public static string SubmitLabel => StringTable.T("logincreateaccountpresenter.create_account", "CREATE ACCOUNT");

        private InputField _month, _year;
        private Button _submit;
        private Text _error;
        private bool _terms;
        private Action<int, int> _onSubmit;
        private Action _onBack;

        public static LoginCreateAccountPresenter Show(GameObject host, Action<int, int> onSubmit, Action onBack)
        {
            var p = host.AddComponent<LoginCreateAccountPresenter>();
            p._onSubmit = onSubmit; p._onBack = onBack;
            p.Build();
            return p;
        }

        private void Build()
        {
            BuildShell(CanvasName, SceneHeroSunrise);
            float y = Title(TitleCopy, SubtitleCopy) + 6f;
            Login3D.Label(Root, "DobLabel", DobLabel, Usable.x + 8f, y, 300f, 30f, 22, Login3D.Dim, false, TextAnchor.MiddleLeft);
            _month = Login3D.Field(Root, "MonthField", StringTable.T("logincreateaccountpresenter.mm", "MM"), Usable.x, y + 34f, 260f, 2, InputField.ContentType.IntegerNumber);
            _year = Login3D.Field(Root, "YearField", StringTable.T("logincreateaccountpresenter.yyyy", "YYYY"), Usable.x + 288f, y + 34f, 260f, 4, InputField.ContentType.IntegerNumber);
            _month.onValueChanged.AddListener(_ => Refresh());
            _year.onValueChanged.AddListener(_ => Refresh());
            Login3D.Checkbox(Root, "TermsCheck", TermsLabel, Usable.x + 4f, y + 126f, Usable.width - 8f, false, on => { _terms = on; Refresh(); });
            _error = Login3D.Label(Root, "Error", string.Empty, Usable.x, y + 190f, Usable.width, 30f, 22, Login3D.Red, false);
            _submit = Login3D.Primary(Root, "Btn_CreateAccount", SubmitLabel, Usable.x + 70f, y + 224f, Usable.width - 140f, Submit, false);
            TextAction("Btn_Back", StringTable.T("logincreateaccountpresenter.back", "BACK"), Usable.x + Usable.width * 0.5f, y + 350f, 200f, () => _onBack?.Invoke());
            Refresh();
        }

        private bool TryRead(out int month, out int year)
        {
            month = year = 0;
            return int.TryParse(_month.text, out month) && int.TryParse(_year.text, out year) && AgeGate.AgeFor(month, year, AgeGate.TrustedNowUtc()) >= 0;
        }

        private void Refresh()
        {
            bool dateOk = TryRead(out _, out _);
            Login3D.SetEnabled(_submit, dateOk && _terms);
            if (_error != null) _error.text = !dateOk && _month.text.Length > 0 && _year.text.Length == 4 ? ErrorCopy : string.Empty;
        }

        private void Submit()
        {
            if (!_terms || !TryRead(out int month, out int year)) return;
            _onSubmit?.Invoke(month, year);
        }
    }
}
