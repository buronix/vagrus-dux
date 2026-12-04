# Changelog

## 0.5.1

- Disable travel, Chart, click, route-colour and camp diagnostics by default. Enable them locally through the BepInEx configuration.
- Keep graph export as a separate opt-in.
- Show **Vagrus Dux** in BepInEx while preserving the original plugin ID and settings.
- Require BepInEx 6 for Unity IL2CPP directly. Document third-party licenses and credit Vagrus Mod Framework as an optional setup.
- Build the ZIP from the current source, including the English documentation and notices.

## 0.5.0

- First package under the **Vagrus Dux** name, based on the Route Navigator prototype tested in-game.
- Route to Chart locations and search areas and highlight known road segments within the movement budget.
- Use yellow for march costs up to half of the effective allowance, rounded up.
- Add a .NET 6 SDK project, Windows and Linux build scripts, and a ZIP for Windows and Proton.
