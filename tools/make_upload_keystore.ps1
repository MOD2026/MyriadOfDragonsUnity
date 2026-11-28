param()

$ErrorActionPreference = 'Stop'
$keytool = Join-Path $env:JAVA_HOME 'bin\keytool.exe'
if (-not (Test-Path -LiteralPath $keytool)) { $keytool = 'keytool.exe' }
$out = 'C:\Users\zihan\secrets\myriad-upload-keystore.jks'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
& $keytool -genkeypair -keystore $out -alias myriad-upload -keyalg RSA -keysize 2048 -validity 10000 -storetype JKS
if ($LASTEXITCODE -ne 0) { throw "keytool failed with exit code $LASTEXITCODE" }
