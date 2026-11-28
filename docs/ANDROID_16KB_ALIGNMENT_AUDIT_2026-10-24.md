# Android 16 KB native alignment audit

Audited without Unity at integration HEAD `b9d85235ab28febb552ef942659b2170593fa0cf`.

Input AAB: `Builds/Android/measure/MyriadOfDragons_MEASURE.aab`  
File length: `181,509,221` bytes  
Bundled tool: Unity 6000.5.6f1 Android SDK Build Tools 36.0.0 `zipalign.exe`

`zipalign -c -P 16 4 <AAB>` returned success. The ELF audit read every `base/lib/arm64-v8a/*.so` entry and required every PT_LOAD `p_align` to be at least `0x4000`.

| Library | PT_LOAD alignment | Result | Package/source |
|---|---:|---|---|
| `lib_burst_generated.so` | `0x4000, 0x4000, 0x4000` | PASS | Unity Burst generated native library |
| `libc++_shared.so` | `0x4000, 0x4000, 0x4000, 0x4000` | PASS | Android/Unity native dependency |
| `libgame.so` | `0x4000, 0x4000, 0x4000` | PASS | Unity player build |
| `libil2cpp.so` | `0x4000, 0x4000, 0x4000, 0x4000` | PASS | Unity IL2CPP |
| `libktx_unity.so` | `0x4000, 0x4000, 0x4000, 0x4000` | PASS | KTX/Unity package native library |
| `libmain.so` | `0x4000, 0x4000, 0x4000, 0x4000` | PASS | Unity player bootstrap |
| `libswappywrapper.so` | `0x4000, 0x4000, 0x4000` | PASS | Android Game SDK/Swappy dependency |
| `libunity.so` | `0x4000, 0x4000, 0x4000, 0x4000` | PASS | Unity player |

No library failed, so no package or Unity-version update is required by this audit. The release-gate script now performs both the ELF check and the bundled `zipalign -c -P 16 4` check and reports `16 KB native alignment: PASS` or `FAIL` instead of `NOT VERIFIED`.
