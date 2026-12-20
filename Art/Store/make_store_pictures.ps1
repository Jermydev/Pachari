# Makes every Steam picture at its exact size from the three finished paintings in Art/Store and the real logo of the game.
# Run from anywhere:  powershell -ExecutionPolicy Bypass -File Art/Store/make_store_pictures.ps1
# The sizes are Steam's (docs/steam_store/steam_facts.md). Nothing here changes the game.
param([string]$Masters = $PSScriptRoot, [string]$Out = (Join-Path $PSScriptRoot "..\..\docs\steam_store\pictures"))
$ErrorActionPreference = "Stop"
Add-Type -Path (Join-Path $PSScriptRoot "StoreArt.cs") -ReferencedAssemblies System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$art = Join-Path $PSScriptRoot "..\..\PachariGame\Assets\Pachari\Art"
$real = [StoreArt]::Load((Resolve-Path (Join-Path $art "Logo\pachari_campfire_logo.png")).Path)
$logo = [StoreArt]::Trim($real)           # fire, logs and name
$name = [StoreArt]::Letters($real, 14)    # only the letters, the same pixels
$wide = [StoreArt]::Load((Join-Path $Masters "key_wide.png"))
$tall = [StoreArt]::Load((Join-Path $Masters "key_tall.png"))
function Save($picture, $file, [bool]$seeThrough = $false) {
    [StoreArt]::SavePng($picture, (Join-Path $Out $file), $seeThrough); "$file $($picture.Width)x$($picture.Height)"; $picture.Dispose()
}

# Store
foreach ($file in "header_capsule_920x430.png", "library_header_920x430.png") {
    $p = [StoreArt]::Cut($wide, 920, 430, .505, .565, .84)
    [StoreArt]::Shade($p, .5, .12, .6, .34, .55); [StoreArt]::Put($p, $name, .5, .16, 590); Save $p $file
}
# Almost only the name, because Steam shows it 120 pixels wide. Orange letters need a dark blue ground: the night sky, with the three heads below.
$p = [StoreArt]::Cut($wide, 462, 174, .5, .385, .58)
[StoreArt]::Put($p, $name, .5, .3, 446); Save $p "small_capsule_462x174.png"
$p = [StoreArt]::Cut($wide, 1232, 706, .505, .53, .94)
[StoreArt]::Shade($p, .5, .18, .6, .42, .5); [StoreArt]::Put($p, $name, .5, .2, 860); Save $p "main_capsule_1232x706.png"
$p = [StoreArt]::Cut($tall, 748, 896, .5, .575, 1)
[StoreArt]::Shade($p, .5, .12, .8, .32, .3); [StoreArt]::Put($p, $name, .5, .15, 690); Save $p "vertical_capsule_748x896.png"
# Calm forest without people, from the game's own camp picture by moonlight.
$moon = [StoreArt]::Load((Resolve-Path (Join-Path $art "Camp\camp_large_moon.png")).Path)
$p = [StoreArt]::Cut($moon, 1438, 810, .5, .5, 1); [StoreArt]::Shade($p, .5, .5, 1.2, 1.2, .45); Save $p "page_background_1438x810.png"

# Library
$p = [StoreArt]::Cut($tall, 600, 900, .5, .5, 1)
[StoreArt]::Shade($p, .5, .13, .85, .3, .45); [StoreArt]::Put($p, $logo, .5, .215, 500); Save $p "library_capsule_600x900.png"
if (Test-Path (Join-Path $Masters "hero_wide.png")) {
    $hero = [StoreArt]::Load((Join-Path $Masters "hero_wide.png"))
    Save ([StoreArt]::Cut($hero, 3840, 1240, .5, .5, 1)) "library_hero_3840x1240.png"
    Save ([StoreArt]::Cut($hero, 1920, 622, .5, .5, 1)) "event_header_1920x622.png"
}
$p = New-Object Drawing.Bitmap 978, 720; $p.SetResolution(96, 96); [StoreArt]::Put($p, $logo, .5, .5, 978); Save $p "library_logo_978x720.png" $true
$p = New-Object Drawing.Bitmap 1280, 267; $p.SetResolution(96, 96); [StoreArt]::Put($p, $name, .5, .5, 1280); Save $p "library_logo_name_only_1280x267.png" $true

# Icons: the fire of the logo. The small ones need a solid ground.
$fire = $real.Clone((New-Object Drawing.Rectangle 520, 138, 496, 496), [Drawing.Imaging.PixelFormat]::Format32bppArgb)
foreach ($icon in @(@("shortcut_icon_512x512.png", 512), @("shortcut_icon_256x256.png", 256), @("app_icon_184x184.jpg", 184))) {
    $p = New-Object Drawing.Bitmap $icon[1], $icon[1]; $p.SetResolution(96, 96)
    $g = [Drawing.Graphics]::FromImage($p); $g.Clear([Drawing.Color]::FromArgb(255, 8, 14, 18)); $g.Dispose()
    [StoreArt]::Put($p, $fire, .5, .5, $icon[1])
    if ($icon[0].EndsWith(".jpg")) { [StoreArt]::SaveJpg($p, (Join-Path $Out $icon[0])); "$($icon[0])"; $p.Dispose() } else { Save $p $icon[0] }
}
$p = [StoreArt]::Cut($wide, 800, 450, .505, .53, .94); Save $p "event_cover_800x450.png"
