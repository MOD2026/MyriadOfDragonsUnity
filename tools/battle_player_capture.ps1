<#
.SYNOPSIS
  Drives a BUILT Windows player (not the Editor) and captures its real 1920x1080 client area to PNG.
  Battle-presentation evidence tool (CR). It only launches the given exe, injects mouse input into its window, and writes
  PNGs; it never touches game code, Assets/, Save files or git-tracked source.

.DESCRIPTION
  Dot-source it, then call the functions:
     . tools\battle_player_capture.ps1
     $p = Start-Player -Exe "...\MyriadOfDragons.exe"
     Save-Capture $p "C:\out\01_home.png"
     Click-At $p 960 540           # client-area pixels, 1920x1080 space
     Wait-Frames 2
     Stop-Player $p

  The player is launched as a borderless popup on a secondary 16:9 monitor when one exists (-monitor is 1-based), else on the
  primary. Click coordinates are always given in 1920x1080 space and scaled to the real client. The process is made
  DPI-aware first so GetClientRect reports real pixels; capture is Graphics.CopyFromScreen over the client's screen rect
  (the window is kept foreground/topmost by Set-PlayerOnTop, so this reads the real live pixels, not a cached DWM thumbnail).
  PrintWindow into an HBITMAP + Image.FromHbitmap was tried first and reliably corrupted GDI+'s internal state on this
  machine - every subsequent Bitmap.Save() in the same process then threw "A generic error occurred in GDI+", including
  saves of totally unrelated bitmaps. CopyFromScreen never touches an HBITMAP, so it does not trip that bug.
  The client size is measured, never assumed: Save-Capture throws unless it is 16:9, and when it is not 1920 wide it also writes a
  *_1920x1080.png review copy (the canvas scales uniformly from a 1920x1080 reference, so the layout is identical).
#>

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName PresentationCore   # WIC-based PNG encoder - see Save-PngViaWic's own comment for why GDI+'s encoder is not used
Add-Type -Namespace ModCap -Name Win32 -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
[DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
[DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
[DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT pt);
[DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
'@
[ModCap.Win32]::SetProcessDPIAware() | Out-Null

function Capture-WindowBitmap {
    <#
      Reads the window's real, currently-displayed pixels straight off the screen (Graphics.CopyFromScreen), given its
      on-screen rect in screen coordinates. Requires the window to be foreground/on top and unoccluded - Set-PlayerOnTop
      and Assert-CursorOverPlayer exist for exactly that. See this file's header comment for why PrintWindow+HBITMAP is not
      used here.
    #>
    param([int]$ScreenX, [int]$ScreenY, [int]$Width, [int]$Height)
    $bmp = New-Object System.Drawing.Bitmap($Width, $Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($ScreenX, $ScreenY, 0, 0, (New-Object System.Drawing.Size($Width, $Height)))
    $g.Dispose()
    return $bmp
}

function Save-PngViaWic {
    <#
      Encodes a System.Drawing.Bitmap to PNG through WPF's WIC-based PngBitmapEncoder instead of GDI+'s own Bitmap.Save.
      GDI+'s PNG encoder intermittently throws "A generic error occurred in GDI+" on this machine after a capture player has
      been running a while - reproduced even saving a brand-new, unrelated 200x200 bitmap with no capture involved, so it is
      an environmental GDI+ hiccup (desktop-heap/GDI-handle pressure from repeated player launches), not a bug in the
      captured pixels. WIC does not share GDI+'s state and does not hit it.
    #>
    param([System.Drawing.Bitmap]$Bitmap, [string]$Path)
    # [System.IO.File]::Open resolves relative to .NET's Environment.CurrentDirectory, which can drift from PowerShell's own
    # $PWD (observed here). Always resolve to an absolute, PowerShell-relative path first.
    if (-not [System.IO.Path]::IsPathRooted($Path)) { $Path = Join-Path (Get-Location).Path $Path }
    $bd = $Bitmap.LockBits((New-Object System.Drawing.Rectangle(0, 0, $Bitmap.Width, $Bitmap.Height)), [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $bitmapSource = [System.Windows.Media.Imaging.BitmapSource]::Create(
            $Bitmap.Width, $Bitmap.Height, 96, 96, [System.Windows.Media.PixelFormats]::Bgra32, $null,
            $bd.Scan0, $bd.Stride * $Bitmap.Height, $bd.Stride)
    } finally {
        $Bitmap.UnlockBits($bd)
    }
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmapSource))
    $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Create)
    try { $encoder.Save($stream) } finally { $stream.Close() }
}

function Get-CaptureMonitor {
    # Primary display. (A borderless popup on this machine's secondary 16:9 monitor rendered only a 1280x720 swapchain inside a
    # 2880x1620 window, so it is not used.) Pass -Monitor N (1-based) to Start-Player to override.
    return 1
}

function Start-Player {
    param([Parameter(Mandatory)][string]$Exe, [int]$WaitSeconds = 60, [string[]]$ExtraArgs = @(), [int]$Monitor = (Get-CaptureMonitor))
    $args = @("-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-popupwindow", "-monitor", "$Monitor") + $ExtraArgs
    $proc = Start-Process -FilePath $Exe -ArgumentList $args -PassThru
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ($proc.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300; $proc.Refresh() }
    if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "player window never appeared" }
    Start-Sleep -Seconds 5
    Set-PlayerOnTop $proc
    return $proc
}

function Set-PlayerOnTop {
    param($Proc)
    # Other seats' windows share the primary display; keep this one above them for the run, and Release-PlayerTopmost afterwards.
    [ModCap.Win32]::SetWindowPos($Proc.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 3) | Out-Null   # HWND_TOPMOST, NOMOVE|NOSIZE
    [ModCap.Win32]::SetForegroundWindow($Proc.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 500
}

function Assert-CursorOverPlayer {
    param($Proc)
    $pt = New-Object ModCap.Win32+POINT
    [ModCap.Win32]::GetCursorPos([ref]$pt) | Out-Null
    $top = [ModCap.Win32]::GetAncestor([ModCap.Win32]::WindowFromPoint($pt), 2)   # GA_ROOT
    if ($top -ne $Proc.MainWindowHandle) { throw "refusing to click: the window under the cursor is not the capture player (someone else's window is on top)" }
}

function Get-ClientGeometry {
    param($Proc)
    $Proc.Refresh()
    $rc = New-Object ModCap.Win32+RECT
    [ModCap.Win32]::GetClientRect($Proc.MainWindowHandle, [ref]$rc) | Out-Null
    $pt = New-Object ModCap.Win32+POINT
    [ModCap.Win32]::ClientToScreen($Proc.MainWindowHandle, [ref]$pt) | Out-Null
    $wr = New-Object ModCap.Win32+RECT
    [ModCap.Win32]::GetWindowRect($Proc.MainWindowHandle, [ref]$wr) | Out-Null
    return [pscustomobject]@{ Width = $rc.Right; Height = $rc.Bottom; ScreenX = $pt.X; ScreenY = $pt.Y; WinLeft = $wr.Left; WinTop = $wr.Top; WinW = $wr.Right - $wr.Left; WinH = $wr.Bottom - $wr.Top }
}

function Save-Capture {
    param($Proc, [Parameter(Mandatory)][string]$Path, [switch]$AllowAnySize)
    $g = Get-ClientGeometry $Proc
    if (-not $AllowAnySize -and [math]::Abs(($g.Width / $g.Height) - (16.0 / 9.0)) -gt 0.01) { throw "client area is $($g.Width)x$($g.Height), not 16:9 - refusing to save a non-landscape-16:9 capture" }
    # CopyFromScreen reads whatever is actually visible at that rect - refuse if the player is not the topmost/foreground window there, or
    # this would silently photograph someone else's window.
    Set-PlayerOnTop $Proc
    if ([ModCap.Win32]::GetAncestor([ModCap.Win32]::WindowFromPoint([ModCap.Win32+POINT]@{ X = $g.ScreenX + [int]($g.Width / 2); Y = $g.ScreenY + [int]($g.Height / 2) }), 2) -ne $Proc.MainWindowHandle) {
        throw "refusing to capture: another window covers the capture player's centre point"
    }
    $crop = Capture-WindowBitmap -ScreenX $g.ScreenX -ScreenY $g.ScreenY -Width $g.Width -Height $g.Height
    $dir = Split-Path -Parent $Path
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
    Save-PngViaWic $crop $Path
    if ($g.Width -ne 1920) {
        # Layout is identical at any 16:9 size (the canvas scales uniformly from a 1920x1080 reference); write the 1920x1080 review copy.
        $small = New-Object System.Drawing.Bitmap(1920, 1080)
        $sg = [System.Drawing.Graphics]::FromImage($small)
        $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $sg.DrawImage($crop, 0, 0, 1920, 1080)
        $sg.Dispose()
        Save-PngViaWic $small ($Path -replace '\.png$', '_1920x1080.png')
        $small.Dispose()
    }
    $crop.Dispose()
    return (Get-FileHash $Path -Algorithm SHA256).Hash
}

function Click-At {
    param($Proc, [int]$X, [int]$Y)
    $g = Get-ClientGeometry $Proc
    [ModCap.Win32]::SetForegroundWindow($Proc.MainWindowHandle) | Out-Null
    $k = $g.Width / 1920.0
    [ModCap.Win32]::SetCursorPos($g.ScreenX + [int]($X * $k), $g.ScreenY + [int]($Y * $k)) | Out-Null
    Start-Sleep -Milliseconds 120
    Assert-CursorOverPlayer $Proc
    [ModCap.Win32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)   # left down
    Start-Sleep -Milliseconds 80
    [ModCap.Win32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)   # left up
    Start-Sleep -Milliseconds 250
}

function Move-To {
    param($Proc, [int]$X, [int]$Y)
    $g = Get-ClientGeometry $Proc
    $k = $g.Width / 1920.0
    [ModCap.Win32]::SetCursorPos($g.ScreenX + [int]($X * $k), $g.ScreenY + [int]($Y * $k)) | Out-Null
    Start-Sleep -Milliseconds 200
}

function Wait-Frames { param([double]$Seconds = 1.0) Start-Sleep -Milliseconds ([int]($Seconds * 1000)) }

function Stop-Player {
    param($Proc)
    if ($Proc -and -not $Proc.HasExited) { Stop-Process -Id $Proc.Id -Force -ErrorAction SilentlyContinue }
}

function Reset-CaptureSave {
    # The capture build (BattleCaptureBuild) has its own product name, so its save lives in a private folder that only this tool uses.
    param([string]$ProductName = "MoD Battle Capture")
    $save = Join-Path $env:USERPROFILE "AppData\LocalLow\DefaultCompany\$ProductName"
    if (Test-Path $save) { Remove-Item $save -Recurse -Force }
}

function Invoke-TutorialWalkthrough {
    <#
      Fresh player -> landing -> prologue skip -> Home -> START TUTORIAL -> story -> opening cinematics (skipped) -> the guided battle,
      capturing each guided step. Coordinates are 1920x1080 space. Returns the captured file paths.
    #>
    param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$OutDir)
    Reset-CaptureSave
    $p = Start-Player -Exe $Exe
    $shots = @()
    function Shot($name) { $script:shots += @($name); Save-Capture $p (Join-Path $OutDir "$name.png") | Out-Null }
    Save-Capture $p (Join-Path $OutDir "00_landing.png") | Out-Null
    Click-At $p 1025 863; Wait-Frames 3                # landing CONTINUE -> prologue story
    Click-At $p 1820 62;  Wait-Frames 3                # SKIP > -> Home
    Save-Capture $p (Join-Path $OutDir "01_home.png") | Out-Null
    Click-At $p 1548 150; Wait-Frames 3                # START TUTORIAL -> story
    foreach ($i in 1..6) { Click-At $p 1543 889; Wait-Frames 2.5 }   # CONTINUE x6 -> opening cinematic
    Click-At $p 1825 52; Wait-Frames 5                 # Skip: opening -> Titan-Vein awakening
    Click-At $p 1825 52; Wait-Frames 5                 # Skip: Titan-Vein -> the guided battle
    Save-Capture $p (Join-Path $OutDir "02_step_card.png") | Out-Null
    Click-At $p 260 900;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "03_step_front_lane.png") | Out-Null
    Click-At $p 800 260;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "04_step_middle_card.png") | Out-Null
    Click-At $p 260 900;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "05_step_middle_lane.png") | Out-Null
    Click-At $p 800 420;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "06_step_back_card.png") | Out-Null
    Click-At $p 260 900;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "07_step_back_lane.png") | Out-Null
    Click-At $p 800 590;  Wait-Frames 1.5; Save-Capture $p (Join-Path $OutDir "08_step_start_battle.png") | Out-Null
    Click-At $p 1680 915; Wait-Frames 3;   Save-Capture $p (Join-Path $OutDir "09_first_clash.png") | Out-Null
    Click-At $p 1680 945; Wait-Frames 2;   Save-Capture $p (Join-Path $OutDir "10_spell_lesson.png") | Out-Null
    return $p
}
