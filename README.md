# Traveling Colonies

RimWorld 1.6 mod that periodically brings in a traveling group looking for a permanent home.

**Difficulty:** this is an intentional ease-up. Free skilled colonists arrive on a timer, so population, doctoring, and research bottlenecks are much softer than vanilla.

## Version

- **v1.3.0** — letter/prisoner/gene fixes; arrivals anywhere in the 2–6 day range
- **v1.2.0** — travelers bear gifts delivered on accept
- **v1.1.0** — random 2–6 day interval, Biotech genes on every arrival, fully random traits
- **v1.0.0** — baseline accept/reject joiners with max Medicine

## Features

- Arrivals every **2–6 in-game days** (any time in that range, not only whole days)
- Group size is random: **1–5** people
- You get an **Accept / Reject** choice letter while they are on the map (expires in 1 day)
- Accept: they join as permanent colonists and **hand over carried gifts**
- Reject: they leave with their gifts
- Each arrival has:
  - **Doctor (Medicine) skill: 20** (max)
  - **Intellectual skill: random 0–20**
  - **Biotech genes** (random xenotype)
  - **Fully random traits**
  - **1–3 gift stacks** (medicine, food, silver, materials, and more)
- Pawn kinds require Caring + Intellectual work so they can doctor and research

## Why it makes the game easier

- Steady access to free skilled people without raids, quests, or trading for recruits
- Maxed doctors improve surgery success, tending quality, and survival from wounds/disease
- Extra Intellectual skill helps research move faster
- Gift supplies soften resource shortages
- Softens early/mid-game shortages of manpower and medical skill
- You still choose who to keep

## Requirements

- RimWorld 1.6
- **Biotech** DLC (for genes/xenotypes)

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
