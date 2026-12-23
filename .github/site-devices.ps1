# Writes the README's Supported devices tables into the site's device list (site/index.html).
# Run it after changing them; pages.yml runs it too before publishing.
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$page = Join-Path $root "site/index.html"
$readme = [IO.File]::ReadAllText((Join-Path $root "README.md")).Replace("`r`n", "`n")
$section = [regex]::Match($readme, '(?s)\n## Supported devices\n(.*?)\n## ').Groups[1].Value

$lines = @("<table>")
$groups = 0; $devices = 0
foreach ($line in $section.Split("`n")) {
  $text = [Net.WebUtility]::HtmlEncode($line).Replace("&#39;", "'").Replace("&quot;", '"')
  if ($line -match '^### ') {
    if ($groups) { $lines += "      </tbody>" }
    $lines += "      <tbody>", ('        <tr class="group"><th colspan="3" scope="rowgroup">' + $text.Substring(4) + '</th></tr>')
    $groups++
  } elseif ($line -match '^\| ' -and $line -notmatch '^\| Device \|') {
    $cells = $text.Trim('|', ' ') -split ' \| '
    if ($cells.Count -ne 4 -or $cells[2] -cnotin "Works", "Partial", "Untested") { throw "Not a device row: $line" }
    $lines += '        <tr><th scope="row">{0}<small>{1}</small></th><td class="{2}">{3}</td><td>{4}</td></tr>' -f $cells[0], $cells[1], $cells[2].ToLower(), $cells[2], $cells[3]
    $devices++
  }
}
if (-not $devices) { throw "No devices found in README.md" }
$lines += "      </tbody>", "  </table>"

$html = [IO.File]::ReadAllText($page)
$newLine = if ($html.Contains("`r`n")) { "`r`n" } else { "`n" }
$start = $html.IndexOf("<table>"); $end = $html.IndexOf("</table>") + "</table>".Length
if ($start -lt 0 -or $end -lt $start) { throw "No table in site/index.html" }
# From the README's first letter to the table's last: "  </table>" keeps its indent.
[IO.File]::WriteAllText($page, $html.Substring(0, $start) + ($lines -join $newLine) + $html.Substring($end))
"$devices devices in $groups groups"
