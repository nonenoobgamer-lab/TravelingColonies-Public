# Traveling Colonies

RimWorld 1.6 mod that periodically brings in a traveling group looking for a permanent home.

**Difficulty:** this is an intentional ease-up. Free skilled colonists arrive on a timer, so population, doctoring, and research bottlenecks are much softer than vanilla.

## Features

- Every **2 in-game days**, a traveling colony arrives at your settlement
- Group size is random: **1–5** people
- You get an **Accept / Reject** choice letter while they are on the map
- Accept: they join as permanent colonists
- Reject: they leave the area
- Each arrival has:
  - **Doctor (Medicine) skill: 20** (max)
  - **Intellectual skill: random 0–20**
- Pawn kinds require Caring + Intellectual work so they can doctor and research

## Why it makes the game easier

- Steady access to free skilled people without raids, quests, or trading for recruits
- Maxed doctors improve surgery success, tending quality, and survival from wounds/disease
- Extra Intellectual skill helps research move faster
- Softens early/mid-game shortages of manpower and medical skill
- You still choose who to keep

## Install

Already linked into:

`C:\Program Files (x86)\Steam\steamapps\common\Rimworld\RimWorld\Mods\TravelingColonies`

1. Launch RimWorld
2. Mods → enable **Traveling Colonies**
3. Restart the game if prompted

## Dev rebuild

From this folder (PowerShell):

```powershell
.\build.ps1
```

Requires the game installed at the default Steam path and `csc.exe` from Visual Studio Build Tools.

## Files

| Path | Purpose |
|------|---------|
| `About/About.xml` | Mod metadata |
| `Defs/` | Incident + pawn kind |
| `Languages/English/Keyed/` | Letter text |
| `Source/` | C# incident worker + 2-day scheduler |
| `Assemblies/TravelingColonies.dll` | Compiled code |
