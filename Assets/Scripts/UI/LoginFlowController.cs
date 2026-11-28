using System;
using System.Collections.Generic;
using MyriadOfDragons.Account;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2: sequences the login screens (docs/LOGIN_PLAN_2026-10-18.md section 3). Welcome -> (age + terms on the first non-guest choice) -> link -> done; an already-linked provider
    /// goes to Link Your Progress; an under-age date goes to Account Restricted. Guest play is always one action away and never needs a provider. Timing only: the decisions are in
    /// <see cref="LoginFlow"/>, <see cref="AccountProviderPolicy"/> and <see cref="AccountLinkService"/>. Not wired into any screen until the reservations for the shared presenters are granted.</summary>
    public sealed class LoginFlowController : MonoBehaviour
    {
        private GameObject _host;
        private IReadOnlyList<AccountProvider> _offered;
        private IAccountAuthClient _client;
        private IProviderTokenSource _tokens;
        private Action _onDone;
        private LoginModalBase _current;
        private AccountProvider _pending;
        private bool _finished;

        /// <summary>Starts the flow. With no offered provider it finishes at once (the player simply continues as a guest).</summary>
        public static LoginFlowController Begin(GameObject host, IReadOnlyList<AccountProvider> offered, IAccountAuthClient client, IProviderTokenSource tokens, Action onDone)
        {
            if (offered == null || offered.Count == 0) { onDone?.Invoke(); return null; }
            var c = host.AddComponent<LoginFlowController>();
            c._host = host; c._offered = offered; c._client = client; c._tokens = tokens; c._onDone = onDone;
            c.ShowWelcome(string.Empty);
            return c;
        }

        /// <summary>Starts at a provider the player already chose (the Settings "link account" row): age and terms first if not answered, then the link.</summary>
        public static LoginFlowController BeginWith(GameObject host, AccountProvider provider, IReadOnlyList<AccountProvider> offered, IAccountAuthClient client, IProviderTokenSource tokens, Action onDone)
        {
            if (offered == null || offered.Count == 0) { onDone?.Invoke(); return null; }
            var c = host.AddComponent<LoginFlowController>();
            c._host = host; c._offered = offered; c._client = client; c._tokens = tokens; c._onDone = onDone;
            c.OnProvider(provider);
            return c;
        }

        /// <summary>Unlink one provider: confirm screen, then <see cref="AccountLinkService.UnlinkAsync"/>. A failure stays on the confirm with a short line; success finishes. isOnlyLinked adds the lose-the-device warning.</summary>
        public static LoginFlowController BeginUnlink(GameObject host, AccountProvider provider, bool isOnlyLinked, IAccountAuthClient client, Action onDone)
        {
            var c = host.AddComponent<LoginFlowController>();
            c._host = host; c._client = client; c._onDone = onDone; c._pending = provider; c._offered = new List<AccountProvider>();
            c.ShowUnlink(isOnlyLinked);
            return c;
        }

        private void ShowUnlink(bool isOnlyLinked)
        {
            var u = LoginUnlinkPresenter.Show(_host, _pending, isOnlyLinked, () => DoUnlink(isOnlyLinked), FinishAsGuest);
            Swap(u);
        }

        private async void DoUnlink(bool isOnlyLinked)
        {
            AccountActionResult r;
            try { r = await AccountLinkService.UnlinkAsync(_client, _pending); }
            catch (Exception) { r = AccountActionResult.Failed; }
            if (_finished) return;
            if (r == AccountActionResult.Success) { Finish(); return; }
            ShowUnlink(isOnlyLinked);
            if (_current is LoginUnlinkPresenter u) u.SetStatus(LoginFlow.FailureCopy(r));
        }

        private void Swap(LoginModalBase next)
        {
            if (_current != null) _current.Close();
            _current = next;
        }

        private void ShowWelcome(string status)
        {
            var w = LoginWelcomePresenter.Show(_host, _offered, OnProvider, FinishAsGuest);
            Swap(w);
            w.SetStatus(status);
        }

        private void OnProvider(AccountProvider provider)
        {
            _pending = provider;
            if (!LoginFlow.AccountsAllowed) { Swap(LoginRestrictedPresenter.Show(_host, FinishAsGuest)); return; }      // already answered as under age: never ask again, never link
            if (!AgeGate.HasAnswered) ShowCreateAccount(); else Link(false);
        }

        private void ShowCreateAccount()
            => Swap(LoginCreateAccountPresenter.Show(_host, OnDateEntered, () => ShowWelcome(string.Empty)));

        private void OnDateEntered(int month, int year)
        {
            AgeGate.TryAnswer(month, year, AgeGate.TrustedNowUtc());
            StartupConsent.Set(true);
            if (AgeGate.IsUnder13) Swap(LoginRestrictedPresenter.Show(_host, FinishAsGuest)); else Link(false);
        }

        private async void Link(bool force)
        {
            AccountActionResult r;
            try { r = await AccountLinkService.LinkAsync(_client, _tokens, _pending, force); }
            catch (Exception) { r = AccountActionResult.Failed; }
            if (_finished) return;
            switch (r)
            {
                case AccountActionResult.Success: Finish(); break;
                case AccountActionResult.AlreadyLinked: Swap(LoginLinkProgressPresenter.Show(_host, () => Link(true), UseOtherAccount)); break;
                default: ShowWelcome(LoginFlow.FailureCopy(r)); break;
            }
        }

        private async void UseOtherAccount()
        {
            AccountActionResult r;
            try { r = await AccountLinkService.SignInAsync(_client, _tokens, _pending); }
            catch (Exception) { r = AccountActionResult.Failed; }
            if (_finished) return;
            if (r == AccountActionResult.Success) Finish(); else ShowWelcome(LoginFlow.FailureCopy(r));
        }

        private void FinishAsGuest() { LoginFlow.MarkGuestChosen(); Finish(); }      // MT-49: the Welcome screen is not shown again on every launch

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            if (_current != null) { _current.Close(); _current = null; }
            Action done = _onDone;
            if (Application.isPlaying) Destroy(this); else DestroyImmediate(this);      // CR-408: Destroy logs an error in EditMode (CLAUDE.md: DestroyImmediate in anything reachable from Initialize)
            done?.Invoke();
        }
    }
}
