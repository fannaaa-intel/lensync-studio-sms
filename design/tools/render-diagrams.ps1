<#
  LenSync Design Pack: renders every ```mermaid block in design/diagrams/*.md to an .svg file
  next to it (one diagram per .md file).

  Needs Microsoft Edge (built into Windows 10/11) and an internet connection to load
  Mermaid from the jsDelivr CDN. Nothing is installed.

  Usage:  powershell -ExecutionPolicy Bypass -File design\tools\render-diagrams.ps1
#>
$ErrorActionPreference = 'Stop'
$diagramDir = Join-Path (Split-Path $PSScriptRoot -Parent) 'diagrams'
$work = Join-Path $env:TEMP 'lensync-diagram-render'
New-Item -ItemType Directory -Force $work | Out-Null

$edge = @(
  "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
  "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge was not found.' }

$template = @'
<!doctype html><html><head><meta charset="utf-8"></head><body>
<script type="text/plain" id="src">__SRC__</script>
<textarea id="out">PENDING</textarea>
<script src="https://cdn.jsdelivr.net/npm/mermaid@11.4.1/dist/mermaid.min.js"></script>
<script>
(async function () {
  var out = document.getElementById('out');
  if (typeof mermaid === 'undefined') { out.textContent = 'ERROR Mermaid did not load'; return; }
  mermaid.initialize({
    startOnLoad: false, theme: 'base', securityLevel: 'strict', htmlLabels: false,
    flowchart: { htmlLabels: false, curve: 'basis', nodeSpacing: 36, rankSpacing: 48, padding: 12 },
    er: { layoutDirection: 'TB', minEntityWidth: 120 },
    themeVariables: {
      fontFamily: 'Bahnschrift, "Segoe UI", sans-serif', fontSize: '14px',
      primaryColor: '#F7F2EA', primaryBorderColor: '#1E1A17', primaryTextColor: '#1E1A17',
      secondaryColor: '#EFE7DA', tertiaryColor: '#FFFDF9', lineColor: '#5A5048',
      clusterBkg: '#FBF8F2', clusterBorder: '#B9AC9A', edgeLabelBackground: '#FFFDF9',
      noteBkgColor: '#F7E8C8', noteBorderColor: '#D49A2A', noteTextColor: '#1E1A17',
      attributeBackgroundColorOdd: '#FFFDF9', attributeBackgroundColorEven: '#F7F2EA'
    }
  });
  try {
    var r = await mermaid.render('lsd', document.getElementById('src').textContent);
    var doc = new DOMParser().parseFromString(r.svg, 'image/svg+xml');
    var svg = doc.documentElement, ns = 'http://www.w3.org/2000/svg';
    var vb = svg.getAttribute('viewBox').split(/[\s,]+/).map(Number), pad = 20;
    vb = [vb[0] - pad, vb[1] - pad, vb[2] + 2 * pad, vb[3] + 2 * pad];
    svg.setAttribute('viewBox', vb.join(' '));
    svg.setAttribute('width', Math.ceil(vb[2])); svg.setAttribute('height', Math.ceil(vb[3]));
    svg.removeAttribute('style');
    var bg = doc.createElementNS(ns, 'rect');
    bg.setAttribute('x', vb[0]); bg.setAttribute('y', vb[1]);
    bg.setAttribute('width', vb[2]); bg.setAttribute('height', vb[3]); bg.setAttribute('fill', '#FFFDF9');
    svg.insertBefore(bg, svg.firstChild);
    var t = doc.createElementNS(ns, 'title'); t.textContent = '__TITLE__';
    svg.insertBefore(t, svg.firstChild);
    out.textContent = new XMLSerializer().serializeToString(svg);
  } catch (e) { out.textContent = 'ERROR ' + (e && e.message ? e.message : e); }
})();
</script></body></html>
'@

$utf8 = New-Object System.Text.UTF8Encoding $false
$failed = 0
foreach ($md in Get-ChildItem $diagramDir -Filter *.md) {
  $text = [IO.File]::ReadAllText($md.FullName)
  $m = [regex]::Match($text, '```mermaid\r?\n([\s\S]*?)```')
  if (-not $m.Success) { continue }
  $titleLine = ([regex]::Match($text, '^#\s+(.+)$', 'Multiline')).Groups[1].Value -replace "'", ''
  $html = $template.Replace('__SRC__', $m.Groups[1].Value).Replace('__TITLE__', $titleLine)
  $page = Join-Path $work ($md.BaseName + '.html')
  [IO.File]::WriteAllText($page, $html, $utf8)
  $dump = Join-Path $work ($md.BaseName + '.dom.txt')
  $url = 'file:///' + ($page -replace '\\', '/')
  Start-Process -FilePath $edge -Wait -NoNewWindow `
    -RedirectStandardOutput $dump -RedirectStandardError (Join-Path $work 'edge-err.txt') `
    -ArgumentList @('--headless=new', '--disable-gpu', '--no-first-run',
                    "--user-data-dir=`"$work\profile`"", '--virtual-time-budget=30000', '--dump-dom', $url)
  $dom = [IO.File]::ReadAllText($dump)
  $o = [regex]::Match($dom, '<textarea id="out">([\s\S]*?)</textarea>')
  $svgText = [System.Net.WebUtility]::HtmlDecode($o.Groups[1].Value)
  if (-not $svgText.StartsWith('<svg')) {
    Write-Warning "$($md.Name): $($svgText.Substring(0, [Math]::Min(300, $svgText.Length)))"
    $failed++
    continue
  }
  $svgText = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<!-- LenSync Design Pack v1 - rendered from $($md.Name) -->`n" + $svgText
  [IO.File]::WriteAllText((Join-Path $diagramDir ($md.BaseName + '.svg')), $svgText, $utf8)
  Write-Output "rendered $($md.BaseName).svg"
}
if ($failed) { exit 1 }
