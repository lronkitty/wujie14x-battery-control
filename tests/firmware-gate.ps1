[CmdletBinding()]
param([string]$AssemblyPath = (Join-Path $PSScriptRoot '../src/Core/bin/Release/net10.0-windows/BatteryCore.dll'))

$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$firmware = $assembly.GetType('WujieBattery.Firmware', $true)
$language = $assembly.GetType('WujieBattery.Language', $true)
$transport = $assembly.GetType('WujieBattery.OemEc', $true)
$ctor = $transport.GetConstructor([Reflection.BindingFlags]'Instance, NonPublic', $null, [type[]]@($firmware, [bool]), $null)
$language.GetMethod('Initialize').Invoke($null, [object[]]@('en'))

$stock = [object[]]@('WUJIE14XA', 'WUJIE14-GX4HRXL', 'N.1.14MRO50', 2, 12, 'AMD Ryzen 7 8845HS w/ Radeon 780M Graphics')
$supported = [Activator]::CreateInstance($firmware, $stock)
if (!$supported.Supported -or $supported.Ec -ne '2.12') { throw 'The supported profile was rejected.' }

$cases = @(
    @{Name='EC 2.08'; Values=@{4=8}; Display='2.08'},
    @{Name='EC 1.32'; Values=@{3=1;4=32}; Display='1.32'},
    @{Name='newer EC'; Values=@{4=13}; Display='2.13'},
    @{Name='missing EC'; Values=@{3=-1;4=-1}; Display='unknown'},
    @{Name='SMBIOS unknown EC'; Values=@{3=255;4=255}; Display='unknown'},
    @{Name='wrong BIOS with 2.12'; Values=@{2='N.1.14MRO19'}; Display='2.12'},
    @{Name='wrong model with 2.12'; Values=@{0='WUJIE14X'}; Display='2.12'},
    @{Name='wrong board with 2.12'; Values=@{1='GX4HRXL'}; Display='2.12'},
    @{Name='wrong processor with 2.12'; Values=@{5='AMD Ryzen 7 7840HS'}; Display='2.12'}
)

foreach ($case in $cases) {
    $values = [object[]]$stock.Clone()
    foreach ($key in $case.Values.Keys) { $values[$key] = $case.Values[$key] }
    $candidate = [Activator]::CreateInstance($firmware, $values)
    if ($candidate.Supported -or $candidate.Ec -ne $case.Display) { throw "Wrong detection result for $($case.Name)." }

    foreach ($writes in $false, $true) {
        try {
            $ctor.Invoke([object[]]@($candidate, $writes)).Dispose()
            throw "Unsupported profile reached the EC transport: $($case.Name)."
        } catch {
            $cause = $_.Exception.GetBaseException()
            if ($cause -isnot [InvalidOperationException] -or
                $cause.Message -notlike 'EC access refused.*Required*BIOS N.1.14MRO50 / EC 2.12*' -or
                $cause.Message -notlike "*Detected*EC $($case.Display)") { throw }
        }
    }
}

'Supported detection and all read/write transport rejection checks passed.'
