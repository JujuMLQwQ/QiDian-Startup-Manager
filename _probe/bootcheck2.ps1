$ErrorActionPreference = 'SilentlyContinue'
Get-WinEvent -ListLog 'Microsoft-Windows-Diagnostics-Performance/Operational' | ForEach-Object { 'DiagPerf enabled=' + $_.IsEnabled + ' records=' + $_.RecordCount }
Get-WinEvent -ListLog 'Microsoft-Windows-Kernel-Boot/Operational' | ForEach-Object { 'KernelBoot enabled=' + $_.IsEnabled + ' records=' + $_.RecordCount }
$b = Get-WinEvent -LogName 'Microsoft-Windows-Kernel-Boot/Operational' -MaxEvents 5
if ($b) { foreach ($x in $b) { $x.Id.ToString() + ' ' + $x.TimeCreated.ToString('MM-dd HH:mm:ss') } } else { 'NO_KERNELBOOT' }
'--- last boot time ---'
(Get-CimInstance Win32_OperatingSystem).LastBootUpTime
