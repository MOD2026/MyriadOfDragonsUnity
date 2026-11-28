[CmdletBinding()]
param(
    [string]$LogPath = "network_watch.log",
    [int]$IntervalSeconds = 5
)

$unityHosts = @(
    "services.api.unity.com",
    "config.uca.cloud.unity3d.com",
    "cdp.cloud.unity3d.com",
    "perf-events.cloud.unity3d.com"
)

$resolvedUnityIps = @{}
foreach ($hostName in $unityHosts) {
    try {
        $addresses = @(Resolve-DnsName -Name $hostName -Type A -ErrorAction Stop |
            Where-Object { $_.IPAddress } |
            Select-Object -ExpandProperty IPAddress -Unique)
        foreach ($address in $addresses) {
            $resolvedUnityIps[$address] = $hostName
        }
    }
    catch {
        Add-Content -LiteralPath $LogPath -Value ("{0} DNS_LOOKUP_FAILED host={1} error={2}" -f (Get-Date -Format o), $hostName, $_.Exception.Message)
    }
}

Add-Content -LiteralPath $LogPath -Value ("{0} WATCH_START process=MyriadOfDragons intervalSeconds={1}" -f (Get-Date -Format o), $IntervalSeconds)

while ($true) {
    $players = @(Get-Process -Name "MyriadOfDragons" -ErrorAction SilentlyContinue)
    if ($players.Count -eq 0) {
        Add-Content -LiteralPath $LogPath -Value ("{0} PLAYER_NOT_FOUND" -f (Get-Date -Format o))
    }
    else {
        foreach ($player in $players) {
            $connections = @(Get-NetTCPConnection -OwningProcess $player.Id -ErrorAction SilentlyContinue |
                Where-Object { $_.State -in @("Established", "SynSent", "SynReceived") })
            if ($connections.Count -eq 0) {
                Add-Content -LiteralPath $LogPath -Value ("{0} pid={1} NONE" -f (Get-Date -Format o), $player.Id)
                continue
            }
            foreach ($connection in $connections) {
                $remote = $connection.RemoteAddress
                $knownHost = if ($resolvedUnityIps.ContainsKey($remote)) { $resolvedUnityIps[$remote] } else { "unknown" }
                $reverse = "unknown"
                try {
                    $ptr = Resolve-DnsName -Name $remote -Type PTR -ErrorAction Stop |
                        Select-Object -First 1 -ExpandProperty NameHost
                    if ($ptr) { $reverse = $ptr.TrimEnd('.') }
                }
                catch { }
                Add-Content -LiteralPath $LogPath -Value ("{0} pid={1} remote={2}:{3} state={4} unityHost={5} reverse={6}" -f (Get-Date -Format o), $player.Id, $remote, $connection.RemotePort, $connection.State, $knownHost, $reverse)
            }
        }
    }
    Start-Sleep -Seconds $IntervalSeconds
}
