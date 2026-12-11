$ErrorActionPreference = 'SilentlyContinue'
$e = Get-WinEvent -LogName 'Microsoft-Windows-Diagnostics-Performance/Operational' -MaxEvents 1
if ($e -eq $null) { 'NO_EVENT'; exit 1 }
'TimeCreated=' + $e.TimeCreated.ToString('yyyy-MM-dd HH:mm:ss')
$xml = $e.ToXml()
$m = [regex]::Match($xml, 'Name="BootTime">(\d+)<')
if ($m.Success) { 'BootTime_ms=' + $m.Groups[1].Value; 'BootTime_s=' + [math]::Round([int]$m.Groups[1].Value / 1000, 1) } else { 'NO_BOOTTIME' }
$m2 = [regex]::Match($xml, 'Name="MainPathBootTime">(\d+)<')
if ($m2.Success) { 'MainPathBootTime_ms=' + $m2.Groups[1].Value }
