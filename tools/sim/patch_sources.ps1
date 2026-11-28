# CR-200: builds patched COPIES of four real game files under obj/patched (the game files are never edited).
# Each patch only wraps a result in a SimHooks call that is the identity while its knob is at the default, so default behaviour = the real code.
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Assets/Scripts')
$out = Join-Path $PSScriptRoot 'obj/patched'
New-Item -ItemType Directory -Force $out | Out-Null
function Patch($rel, $rules) {
    $src = Join-Path $root $rel
    $text = [System.IO.File]::ReadAllText($src)
    foreach ($r in $rules) {
        $rx = [regex]::new($r.Pattern, [System.Text.RegularExpressions.RegexOptions]::Singleline)
        $n = $rx.Matches($text).Count
        if ($n -ne $r.Count) { throw "patch '$($r.Name)' in $rel matched $n times, expected $($r.Count): the game file changed, update patch_sources.ps1" }
        $text = $rx.Replace($text, $r.Replace)
    }
    $dest = Join-Path $out ([System.IO.Path]::GetFileName($rel))
    if (-not (Test-Path $dest) -or [System.IO.File]::ReadAllText($dest) -ne $text) { [System.IO.File]::WriteAllText($dest, $text) }
}
Patch 'Battle/AvatarSpell.cs' @(
    @{ Name = 'strike'; Count = 1; Pattern = 'int dealt = Math\.Min\(Magnitude, opponent\.AvatarHealth\);'; Replace = 'int dealt = Math.Min(Math.Min(Magnitude, global::SimHooks.StrikeCap(opponent)), opponent.AvatarHealth);' }
)
$gold = @{ Name = 'gold'; Pattern = 'PlayerEmpireData\.(GoldCostFor\w+Upgrade)\(([^()]*)\)'; Replace = 'global::SimHooks.G(PlayerEmpireData.$1($2))' }
$timer = @{ Name = 'timer'; Pattern = 'EmpireConstructionTimer\.DurationSecondsForTargetLevel\(([^()]*)\)'; Replace = 'global::SimHooks.T(EmpireConstructionTimer.DurationSecondsForTargetLevel($1))' }
$mat = @{ Name = 'materials'; Pattern = 'EmpireMaterialsLadder\.CostBetween\(([^()]*)\)'; Replace = 'global::SimHooks.M(EmpireMaterialsLadder.CostBetween($1))' }
Patch 'Empire/EmpireUpgradeQuote.cs' @(($gold + @{ Count = 3 }), ($timer + @{ Count = 1 }), ($mat + @{ Count = 1 }))
Patch 'Empire/EmpireConstructionRules.cs' @(($gold + @{ Count = 3 }), ($timer + @{ Count = 1 }), ($mat + @{ Count = 4 }))
Patch 'Empire/PlayerEmpireData.cs' @(
    @{ Name = 'barracks'; Count = 1; Pattern = 'public const float BarracksUpgradeScale = ([0-9.]+)f;'; Replace = 'public static float BarracksUpgradeScale => global::SimHooks.BarracksScale < 0f ? $1f : global::SimHooks.BarracksScale;' }
)
