using System.Collections.Generic;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>LOGIN-2 capture: the six UX91_LoginOnboarding screens built by the real presenters at 1920x1080, written to artifacts/mock_login_*_&lt;tag&gt;/ for comparison with
    /// APPROVED_ART/SCREENS_PAINTED/Approved_2026-10-12b/UX91_LoginOnboarding_1920x1080.png. A CAPTURE RUN, not a test run (owner 2026-10-11); it asserts nothing about behaviour.
    /// NOT RUN by the author: capture needs the capture lock held by CR.</summary>
    public partial class MockProofCapture
    {
        [Test]
        public void CaptureLoginScreens()
        {
            // Welcome, once per platform set the policy produces (Android: Google + Facebook; iOS: Apple + Facebook)
            var android = AccountProviderPolicy.Offered(AccountPlatform.Android, new ProviderAvailability { google = true, facebook = true, apple = true });
            var ios = AccountProviderPolicy.Offered(AccountPlatform.Ios, new ProviderAvailability { google = true, facebook = true, apple = true });

            var wa = LoginWelcomePresenter.Show(Host("MockLoginWelcomeAndroid"), android, _ => { }, () => { });
            Capture("login_welcome_android", wa.CanvasObjectForTests);
            Object.DestroyImmediate(wa.CanvasObjectForTests);

            var wi = LoginWelcomePresenter.Show(Host("MockLoginWelcomeIos"), ios, _ => { }, () => { });
            Capture("login_welcome_ios", wi.CanvasObjectForTests);
            Object.DestroyImmediate(wi.CanvasObjectForTests);

            var create = LoginCreateAccountPresenter.Show(Host("MockLoginCreate"), (m, y) => { }, () => { });
            Capture("login_createaccount", create.CanvasObjectForTests);
            Object.DestroyImmediate(create.CanvasObjectForTests);

            var returning = LoginReturningPresenter.Show(Host("MockLoginReturning"), "ArdenVale", () => { }, () => { });
            Capture("login_returning", returning.CanvasObjectForTests);
            Object.DestroyImmediate(returning.CanvasObjectForTests);

            var link = LoginLinkProgressPresenter.Show(Host("MockLoginLink"), () => { }, () => { });
            Capture("login_linkprogress", link.CanvasObjectForTests);
            Object.DestroyImmediate(link.CanvasObjectForTests);

            var signOut = LoginSignOutPresenter.Show(Host("MockLoginSignOut"), () => { }, () => { });
            Capture("login_signout", signOut.CanvasObjectForTests);
            Object.DestroyImmediate(signOut.CanvasObjectForTests);

            var unlink = LoginUnlinkPresenter.Show(Host("MockLoginUnlink"), AccountProvider.Facebook, true, () => { }, () => { });
            Capture("login_unlink", unlink.CanvasObjectForTests);
            Object.DestroyImmediate(unlink.CanvasObjectForTests);

            var restricted = LoginRestrictedPresenter.Show(Host("MockLoginRestricted"), () => { });
            Capture("login_restricted", restricted.CanvasObjectForTests);
            Object.DestroyImmediate(restricted.CanvasObjectForTests);
        }
    }
}
