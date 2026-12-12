param([string]$srcDir, [string]$outFile, [string]$refDir = "/tmp/nupkg/net40/build/.NETFramework/v4.0")
$ErrorActionPreference = "Stop"

Add-Type -Path "/tmp/nupkg/common/lib/netstandard2.0/Microsoft.CodeAnalysis.dll"
Add-Type -Path "/tmp/nupkg/csharp/lib/netstandard2.0/Microsoft.CodeAnalysis.CSharp.dll"

$want = @("mscorlib.dll","System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll","System.Xml.dll")
$refs = New-Object 'System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]'
foreach ($n in $want) {
  $p = Join-Path $refDir $n
  if (Test-Path $p) { $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($p)) }
}

$trees = New-Object 'System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]'
Get-ChildItem -Path $srcDir -Filter *.cs | Sort-Object Name | ForEach-Object {
  $text = [System.IO.File]::ReadAllText($_.FullName)
  $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text, [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::new([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp4), $_.FullName)
  $trees.Add($tree)
}

$opt = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
$opt = $opt.WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)

$comp = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create("LanShareKit", $trees, $refs, $opt)

$outDir = Split-Path -Parent $outFile
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
# app-ui.ico 作为托管资源嵌进 exe：MainForm.LoadAppIcon() 首选读它。
# 不嵌的话窗口图标只能靠 ExtractAssociatedIcon 兜底，部分机器上会退回默认三色方块。
$resList = New-Object 'System.Collections.Generic.List[Microsoft.CodeAnalysis.ResourceDescription]'
$ico = Join-Path $srcDir "app-ui.ico"
if (Test-Path $ico) {
  $mk = { [System.IO.File]::OpenRead($ico) }.GetNewClosure()
  $resList.Add([Microsoft.CodeAnalysis.ResourceDescription]::new("app-ui.ico", "app-ui.ico", [System.Func[System.IO.Stream]]$mk, $true))
  Write-Output ("RES app-ui.ico " + (Get-Item $ico).Length + " bytes")
} else {
  Write-Output "WARN 找不到 app-ui.ico，窗口图标将退回兜底路径"
}

$fs = [System.IO.File]::Create($outFile)
$emit = $comp.Emit($fs, $null, $null, $null, [System.Collections.Generic.IEnumerable[Microsoft.CodeAnalysis.ResourceDescription]]$resList, $null, $null)
$fs.Close()

$errs = 0
foreach ($d in $emit.Diagnostics) {
  if ($d.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error) { Write-Output ("ERR " + $d.ToString()); $errs++ }
  elseif ($d.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Warning) { Write-Output ("WARN " + $d.ToString()) }
}
if ($emit.Success) { Write-Output ("SUCCESS size=" + (Get-Item $outFile).Length) } else { Write-Output ("FAILED errors=" + $errs) }