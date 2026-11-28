# Android phone sideload steps

Use only an APK supplied by the owner/CC13. A Play AAB is not installed directly by tapping it.

1. On the phone open **Settings → About phone** and tap **Build number** seven times until Developer options are enabled.
2. Go to **Settings → System → Developer options**. Enable **USB debugging** only for this test phone.
3. Connect the phone to this PC with a data-capable USB cable. Unlock the phone and accept the RSA debugging prompt.
4. On the PC copy the supplied `.apk` to a simple folder such as `C:\Users\<you>\Downloads\MoD-Test.apk`, or use the owner-approved file-transfer window.
5. On the phone open Files, browse to Downloads, tap the APK, and allow **Install unknown apps** for Files when Android asks. Return and tap Install.
6. Launch **Myriad of Dragons** and record the phone model, Android version, screen size, and APK version. Do not enter payment details unless the owner explicitly approves a test product.
7. Check the visual basics: backdrop sharpness; card art and no black boxes; text clipping in each supplied language; Chinese/Thai fallback glyphs; back button and return destinations.
8. Check Home/Empire, Campaign and Battle: controls are inside the safe area, cards can be placed, victory/defeat returns correctly, and no old kit is visible.
9. Check account and social routes: guest launch, age/consent, login, Guild/chat moderation, Friends, and account deletion entry. Report any permission prompt that lacks an expected feature.
10. Check Shop and odds: prices/labels, purchase-disabled behavior when authority is unavailable, odds disclosure before purchase, Settings, notifications, and no crash/ANR. Send screenshots, version code, and exact steps for every issue.

Uninstall the test APK from **Settings → Apps → Myriad of Dragons** when finished, and disable USB debugging if the phone is not a development device.
