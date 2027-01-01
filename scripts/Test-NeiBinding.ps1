# SPDX-License-Identifier: GPL-3.0-only
# Requires PowerShell 7. Reads installed assemblies and binds contracts without Unity or plugin startup.
param(
    [Parameter(Mandatory)] [string]$GameRoot,
    [string]$NeiAssembly = (Join-Path $GameRoot 'BepInEx/plugins/NotEnoughItems/NotEnoughItems.dll'),
    [string]$TerminalAssembly = (Join-Path $PSScriptRoot '../dist/UnknownInventoryTerminal.dll')
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'CasualtiesUnknown_Data/Managed'
$managedNames = @('UnityEngine.CoreModule', 'UnityEngine', 'UnityEngine.IMGUIModule', 'UnityEngine.UI',
    'UnityEngine.UIModule', 'UnityEngine.Physics2DModule', 'UnityEngine.TextRenderingModule', 'Unity.TextMeshPro', 'Assembly-CSharp')
$references = @($managedNames | ForEach-Object { Join-Path $managed "$_.dll" })
$references += @('BepInEx/core/BepInEx.dll', 'BepInEx/core/0Harmony.dll', 'BepInEx/plugins/CUCoreLib.dll') |
    ForEach-Object { Join-Path $GameRoot $_ }
$references += Join-Path (Split-Path $TerminalAssembly) 'UnknownInventoryTerminal.Core.dll'
foreach ($path in $references) { [void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $path).Path) }
$nei = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $NeiAssembly).Path)
$terminal = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $TerminalAssembly).Path)
$plugin = $nei.GetType('NotEnoughItems.Plugin', $true)
$instance = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($plugin)
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$bindingType = $terminal.GetType('UnknownInventoryTerminal.NeiBridge+Binding', $true)
$binding = $bindingType.GetConstructors($flags)[0].Invoke(@($instance))
foreach ($field in '_lookup', '_orders') {
    # Force lazy reflection binding, not the native actions that use these contracts.
    if ($null -eq $bindingType.GetField($field, $flags).GetValue($binding).Value) { throw "Failed to bind $field" }
}
$version = ($plugin.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'BepInPlugin' }).ConstructorArguments[2].Value
Write-Output "NEI $version`: query, lookup and order contracts bound successfully (no Unity calls)."
