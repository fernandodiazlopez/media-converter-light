# Batch media converter (uses ffmpeg).
# GUI:  double-click Convertir.bat
# CLI:  powershell -File Convertir.ps1 -Format mp4 [-OutDir D:\out] [-DeleteOriginals] a.mov b.avi

[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Format,
    [string]$OutDir,
    [switch]$DeleteOriginals,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Files
)

$ErrorActionPreference = 'Stop'

$VideoFormats = @('mp4', 'mkv', 'mov', 'avi', 'webm', 'gif')
$AudioFormats = @('mp3', 'wav', 'aac', 'm4a', 'flac', 'ogg')
$AllFormats   = $VideoFormats + $AudioFormats
$InputFilter  = 'Media files|*.mov;*.mp4;*.avi;*.mkv;*.webm;*.wmv;*.flv;*.m4v;*.3gp;*.mpg;*.mpeg;*.ts;*.mp3;*.wav;*.aac;*.m4a;*.flac;*.ogg;*.wma;*.opus|All files|*.*'

function Find-Ffmpeg {
    $cmd = Get-Command ffmpeg -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $pkgs = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'
    if (Test-Path $pkgs) {
        $hit = Get-ChildItem $pkgs -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($hit) { return $hit.FullName }
    }
    throw 'ffmpeg not found. Install it with: winget install Gyan.FFmpeg'
}

function Get-CodecArgs([string]$fmt) {
    switch ($fmt) {
        'mp4'  { '-c:v libx264 -crf 20 -preset medium -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart' }
        'mov'  { '-c:v libx264 -crf 20 -preset medium -pix_fmt yuv420p -c:a aac -b:a 192k' }
        'mkv'  { '-c:v libx264 -crf 20 -preset medium -c:a aac -b:a 192k' }
        'avi'  { '-c:v mpeg4 -q:v 3 -c:a libmp3lame -b:a 192k' }
        'webm' { '-c:v libvpx-vp9 -crf 32 -b:v 0 -c:a libopus -b:a 128k' }
        'gif'  { '-vf "fps=12,scale=480:-1:flags=lanczos" -an' }
        'mp3'  { '-vn -c:a libmp3lame -b:a 192k' }
        'wav'  { '-vn -c:a pcm_s16le' }
        'aac'  { '-vn -c:a aac -b:a 192k' }
        'm4a'  { '-vn -c:a aac -b:a 192k' }
        'flac' { '-vn -c:a flac' }
        'ogg'  { '-vn -c:a libvorbis -q:a 5' }
        default { throw "Unsupported format: $fmt" }
    }
}

# Converts one file. Returns an object with Ok, Output, Message.
# The original is deleted only if ffmpeg exited with 0 and the output file exists and is not empty.
function Convert-One {
    param([string]$Ffmpeg, [string]$InFile, [string]$Fmt, [string]$OutFolder, [bool]$Delete, [scriptblock]$Tick)

    $dir  = if ($OutFolder) { $OutFolder } else { Split-Path -Parent $InFile }
    $base = [IO.Path]::GetFileNameWithoutExtension($InFile)
    $out  = Join-Path $dir "$base.$Fmt"

    if ([IO.Path]::GetFullPath($out) -ieq [IO.Path]::GetFullPath($InFile)) {
        return [pscustomobject]@{ Ok = $false; Output = $out; Message = 'Skipped: input and output are the same file' }
    }
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }

    $argLine = '-y -hide_banner -loglevel error -i "{0}" {1} "{2}"' -f $InFile, (Get-CodecArgs $Fmt), $out
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = $Ffmpeg
    $psi.Arguments = $argLine
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardError = $true
    $proc = [Diagnostics.Process]::Start($psi)
    $errTask = $proc.StandardError.ReadToEndAsync()
    while (-not $proc.WaitForExit(200)) { if ($Tick) { & $Tick } }
    $err = $errTask.Result.Trim()

    $good = ($proc.ExitCode -eq 0) -and (Test-Path -LiteralPath $out) -and ((Get-Item -LiteralPath $out).Length -gt 0)
    if (-not $good) {
        if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Force -ErrorAction SilentlyContinue }
        $msg = if ($err) { ($err -split "`n" | Select-Object -Last 2) -join ' ' } else { "ffmpeg exit code $($proc.ExitCode)" }
        return [pscustomobject]@{ Ok = $false; Output = $out; Message = $msg }
    }
    $note = 'OK'
    if ($Delete) {
        try { Remove-Item -LiteralPath $InFile -Force -ErrorAction Stop; $note = 'OK, original deleted' }
        catch { $note = 'OK, but could not delete original: ' + $_.Exception.Message }
    }
    [pscustomobject]@{ Ok = $true; Output = $out; Message = $note }
}

$ffmpeg = Find-Ffmpeg

# ---------- CLI mode ----------
if ($Files -and $Format) {
    $Format = $Format.TrimStart('.').ToLower()
    if ($AllFormats -notcontains $Format) { throw "Format must be one of: $($AllFormats -join ', ')" }
    $fail = 0
    foreach ($f in $Files) {
        try {
            $full = (Resolve-Path -LiteralPath $f).Path
            $r = Convert-One -Ffmpeg $ffmpeg -InFile $full -Fmt $Format -OutFolder $OutDir -Delete $DeleteOriginals.IsPresent
        } catch {
            $r = [pscustomobject]@{ Ok = $false; Message = $_.Exception.Message }
        }
        if (-not $r.Ok) { $fail++ }
        '{0}  {1}  ->  {2}' -f $(if ($r.Ok) { 'OK  ' } else { 'FAIL' }), (Split-Path -Leaf $f), $r.Message
    }
    exit $(if ($fail) { 1 } else { 0 })
}

# ---------- GUI mode ----------
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()

$form = New-Object Windows.Forms.Form
$form.Text = 'Media converter'
$form.Size = New-Object Drawing.Size(760, 560)
$form.MinimumSize = New-Object Drawing.Size(760, 560)
$form.StartPosition = 'CenterScreen'
$form.AllowDrop = $true
$form.Font = New-Object Drawing.Font('Segoe UI', 9)

$list = New-Object Windows.Forms.ListView
$list.View = 'Details'; $list.FullRowSelect = $true; $list.GridLines = $true
$list.Location = New-Object Drawing.Point(12, 48)
$list.Size = New-Object Drawing.Size(720, 270)
$list.Anchor = 'Top,Left,Right,Bottom'
[void]$list.Columns.Add('File', 380)
[void]$list.Columns.Add('Folder', 200)
[void]$list.Columns.Add('Status', 120)

function Add-Paths([string[]]$paths) {
    foreach ($p in $paths) {
        if (Test-Path -LiteralPath $p -PathType Container) {
            Add-Paths (Get-ChildItem -LiteralPath $p -File -Recurse | ForEach-Object FullName)
            continue
        }
        if ($list.Items | Where-Object { $_.Tag -eq $p }) { continue }
        $it = New-Object Windows.Forms.ListViewItem([IO.Path]::GetFileName($p))
        [void]$it.SubItems.Add((Split-Path -Parent $p))
        [void]$it.SubItems.Add('Waiting')
        $it.Tag = $p
        [void]$list.Items.Add($it)
    }
}

$form.Add_DragEnter({ if ($_.Data.GetDataPresent([Windows.Forms.DataFormats]::FileDrop)) { $_.Effect = 'Copy' } })
$form.Add_DragDrop({ Add-Paths ($_.Data.GetData([Windows.Forms.DataFormats]::FileDrop)) })
$list.AllowDrop = $true
$list.Add_DragEnter({ if ($_.Data.GetDataPresent([Windows.Forms.DataFormats]::FileDrop)) { $_.Effect = 'Copy' } })
$list.Add_DragDrop({ Add-Paths ($_.Data.GetData([Windows.Forms.DataFormats]::FileDrop)) })

$btnAdd = New-Object Windows.Forms.Button
$btnAdd.Text = 'Add files...'; $btnAdd.Location = New-Object Drawing.Point(12, 12); $btnAdd.Size = New-Object Drawing.Size(100, 28)
$btnAdd.Add_Click({
    $dlg = New-Object Windows.Forms.OpenFileDialog
    $dlg.Multiselect = $true; $dlg.Filter = $InputFilter
    if ($dlg.ShowDialog() -eq 'OK') { Add-Paths $dlg.FileNames }
})

$btnFolder = New-Object Windows.Forms.Button
$btnFolder.Text = 'Add folder...'; $btnFolder.Location = New-Object Drawing.Point(118, 12); $btnFolder.Size = New-Object Drawing.Size(100, 28)
$btnFolder.Add_Click({
    $dlg = New-Object Windows.Forms.FolderBrowserDialog
    if ($dlg.ShowDialog() -eq 'OK') {
        Add-Paths (Get-ChildItem -LiteralPath $dlg.SelectedPath -File | Where-Object { $_.Extension -match '^\.(mov|mp4|avi|mkv|webm|wmv|flv|m4v|3gp|mpg|mpeg|ts|mp3|wav|aac|m4a|flac|ogg|wma|opus)$' } | ForEach-Object FullName)
    }
})

$btnRemove = New-Object Windows.Forms.Button
$btnRemove.Text = 'Remove selected'; $btnRemove.Location = New-Object Drawing.Point(224, 12); $btnRemove.Size = New-Object Drawing.Size(110, 28)
$btnRemove.Add_Click({ foreach ($i in @($list.SelectedItems)) { $list.Items.Remove($i) } })

$btnClear = New-Object Windows.Forms.Button
$btnClear.Text = 'Clear'; $btnClear.Location = New-Object Drawing.Point(340, 12); $btnClear.Size = New-Object Drawing.Size(70, 28)
$btnClear.Add_Click({ $list.Items.Clear() })

$lblFmt = New-Object Windows.Forms.Label
$lblFmt.Text = 'Convert to:'; $lblFmt.Location = New-Object Drawing.Point(12, 335); $lblFmt.AutoSize = $true
$lblFmt.Anchor = 'Left,Bottom'
$cmb = New-Object Windows.Forms.ComboBox
$cmb.DropDownStyle = 'DropDownList'; $cmb.Location = New-Object Drawing.Point(90, 331); $cmb.Size = New-Object Drawing.Size(90, 24)
$cmb.Anchor = 'Left,Bottom'
$AllFormats | ForEach-Object { [void]$cmb.Items.Add($_) }
$cmb.SelectedItem = 'mp4'

$chkSame = New-Object Windows.Forms.CheckBox
$chkSame.Text = 'Save next to the original file'; $chkSame.Checked = $true
$chkSame.Location = New-Object Drawing.Point(200, 333); $chkSame.AutoSize = $true; $chkSame.Anchor = 'Left,Bottom'

$txtOut = New-Object Windows.Forms.TextBox
$txtOut.Location = New-Object Drawing.Point(12, 365); $txtOut.Size = New-Object Drawing.Size(610, 24)
$txtOut.Anchor = 'Left,Right,Bottom'; $txtOut.Enabled = $false
$btnOut = New-Object Windows.Forms.Button
$btnOut.Text = 'Browse...'; $btnOut.Location = New-Object Drawing.Point(630, 363); $btnOut.Size = New-Object Drawing.Size(100, 28)
$btnOut.Anchor = 'Right,Bottom'; $btnOut.Enabled = $false
$btnOut.Add_Click({
    $dlg = New-Object Windows.Forms.FolderBrowserDialog
    if ($dlg.ShowDialog() -eq 'OK') { $txtOut.Text = $dlg.SelectedPath }
})
$chkSame.Add_CheckedChanged({ $txtOut.Enabled = -not $chkSame.Checked; $btnOut.Enabled = -not $chkSame.Checked })

$chkDel = New-Object Windows.Forms.CheckBox
$chkDel.Text = 'Delete the original after a successful conversion'
$chkDel.Location = New-Object Drawing.Point(12, 400); $chkDel.AutoSize = $true; $chkDel.Anchor = 'Left,Bottom'

$bar = New-Object Windows.Forms.ProgressBar
$bar.Location = New-Object Drawing.Point(12, 435); $bar.Size = New-Object Drawing.Size(720, 20)
$bar.Anchor = 'Left,Right,Bottom'
$lblStatus = New-Object Windows.Forms.Label
$lblStatus.Text = 'Add files or drag them into this window.'
$lblStatus.Location = New-Object Drawing.Point(12, 462); $lblStatus.Size = New-Object Drawing.Size(600, 20); $lblStatus.Anchor = 'Left,Right,Bottom'

$btnGo = New-Object Windows.Forms.Button
$btnGo.Text = 'Convert'; $btnGo.Location = New-Object Drawing.Point(632, 480); $btnGo.Size = New-Object Drawing.Size(100, 34)
$btnGo.Anchor = 'Right,Bottom'
$btnGo.Add_Click({
    if ($list.Items.Count -eq 0) { [void][Windows.Forms.MessageBox]::Show('Add at least one file.'); return }
    $fmt = [string]$cmb.SelectedItem
    $outFolder = $null
    if (-not $chkSame.Checked) {
        if (-not $txtOut.Text) { [void][Windows.Forms.MessageBox]::Show('Choose an output folder.'); return }
        $outFolder = $txtOut.Text
    }
    $del = $chkDel.Checked
    if ($del) {
        $ans = [Windows.Forms.MessageBox]::Show('The original files will be deleted after each successful conversion. Continue?', 'Confirm', 'YesNo', 'Warning')
        if ($ans -ne 'Yes') { return }
    }
    $btnGo.Enabled = $false; $btnAdd.Enabled = $false; $btnFolder.Enabled = $false
    $bar.Maximum = $list.Items.Count; $bar.Value = 0
    $ok = 0; $bad = 0; $n = 0
    foreach ($it in @($list.Items)) {
        $n++
        $lblStatus.Text = "Converting $n of $($list.Items.Count): $($it.Text)"
        $it.SubItems[2].Text = 'Converting...'
        [Windows.Forms.Application]::DoEvents()
        try {
            $r = Convert-One -Ffmpeg $ffmpeg -InFile $it.Tag -Fmt $fmt -OutFolder $outFolder -Delete $del -Tick { [Windows.Forms.Application]::DoEvents() }
        } catch {
            $r = [pscustomobject]@{ Ok = $false; Message = $_.Exception.Message }
        }
        if ($r.Ok) { $ok++; $it.SubItems[2].Text = 'Done'; $it.ForeColor = [Drawing.Color]::DarkGreen }
        else { $bad++; $it.SubItems[2].Text = 'Failed'; $it.ForeColor = [Drawing.Color]::Firebrick; $it.ToolTipText = $r.Message }
        $bar.Value = $n
    }
    $lblStatus.Text = "Finished: $ok converted, $bad failed."
    $btnGo.Enabled = $true; $btnAdd.Enabled = $true; $btnFolder.Enabled = $true
})

$form.Controls.AddRange(@($btnAdd, $btnFolder, $btnRemove, $btnClear, $list, $lblFmt, $cmb, $chkSame, $txtOut, $btnOut, $chkDel, $bar, $lblStatus, $btnGo))
[void]$form.ShowDialog()
