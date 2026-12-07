param([string] $Revision = '654230017d4f5ee3e6a59a769ffc40cf61001e3f')
$ErrorActionPreference = 'Stop'
if ($Revision -cnotmatch '^[0-9a-f]{40}$') { throw 'Supply the full discord-api-spec commit SHA.' }
$spec = Invoke-RestMethod "https://raw.githubusercontent.com/discord/discord-api-spec/$Revision/specs/openapi.json"
$lines = [Collections.Generic.List[string]]::new()
$lines.Add("// Generated from discord/discord-api-spec at $Revision (MIT).")
$lines.Add('// Regenerate with tools/Update-DiscordApi.ps1.')
$lines.Add('namespace CordSharp.Core;')
$lines.Add('')
$lines.Add('public static class DiscordApi')
$lines.Add('{')
$count = 0
foreach ($path in $spec.paths.PSObject.Properties | Sort-Object Name) {
    foreach ($verb in $path.Value.PSObject.Properties | Sort-Object Name) {
        if ($verb.Name -notin @('get','post','put','patch','delete')) { continue }
        $op = $verb.Value
        if (-not ($op.security | Where-Object { $_.PSObject.Properties.Name -contains 'BotToken' })) { continue }
        $name = (($op.operationId -split '_') | ForEach-Object { $_.Substring(0,1).ToUpperInvariant() + $_.Substring(1) }) -join ''
        $method = [Globalization.CultureInfo]::InvariantCulture.TextInfo.ToTitleCase($verb.Name)
        $route = $path.Name.TrimStart('/')
        if ($name -cnotmatch '^[A-Za-z][A-Za-z0-9]*$' -or $route -cnotmatch '^[a-zA-Z0-9{}@._/\-]+$') { throw "Unexpected operation: $name $route" }
        $lines.Add("    public static DiscordApiOperation $name { get; } = new(HttpMethod.$method, `"$route`");")
        $count++
    }
}
$lines.Add('}')
$target = Join-Path $PSScriptRoot '../CordSharp/Rest/Generated/DiscordApi.Generated.cs'
[IO.File]::WriteAllText($target, ($lines -join [char]10) + [char]10, [Text.UTF8Encoding]::new($false))
Write-Output "Generated $count bot operations from $Revision."
