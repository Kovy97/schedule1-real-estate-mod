# T.R.M — The Real Estate Mod

A MelonLoader mod for **Schedule I** that adds a property investment system. Buy apartments and buildings across all 6 regions, hire engineers and janitors, collect rent, and build a real estate empire.

## Requirements

| Requirement | Version |
|---|---|
| Schedule I | latest |
| MelonLoader | 0.7.1+ |
| S1API | latest |
| KowyxUI | latest |

## Installation

1. Install [MelonLoader](https://melonwiki.xyz/) for Schedule I
2. Install [S1API](https://www.nexusmods.com/schedule1/mods/) (required dependency)
3. Download the latest release from [Releases](../../releases)
4. Place `Kowyx_TRM.dll` in `Schedule I/Mods/`
5. Place `KowyxUI.dll` in `Schedule I/UserLibs/`

## Features

- Properties across all 6 regions (Docks, Downtown, Suburbia, Northtown, Uptown, Westville)
- Hire engineers for maintenance and janitors for income boost
- Property value tracking with sparkline charts
- Tenant management and rent collection
- Modern dashboard UI with portfolio overview
- Save/load persistent investment data

## Building from Source

```bash
# 1. Update GameDir in Directory.Build.props
# 2. Build KowyxUI first (UserLibs/KowyxUI.dll)
cd RealEstateMod
dotnet build --configuration Release
# Output: Schedule I/Mods/Kowyx_TRM.dll
```

## License

All rights reserved — Kowyx
