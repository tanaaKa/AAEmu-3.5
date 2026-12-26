#Requires -RunAsAdministrator

# Opens the ports of the ArcheAge 3.5 server for players in the Windows firewall.
# It only touches its own rule. Run it with -Remove to close the ports again.

param(
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$ruleName = 'AAEmu 3.5 server'
$ports = @(
    1337   # Login
    1339   # Game
    1350   # Stream
)

Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue | Remove-NetFirewallRule

if ($Remove) {
    Write-Host 'The rule of the 3.5 server is gone.'
    return
}

New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow -Protocol TCP `
    -LocalPort $ports -Profile Any | Out-Null

Write-Host "Allowed TCP: $($ports -join ', ')" -ForegroundColor Green
Write-Host 'Open the same ports in the firewall of your hosting provider.'
