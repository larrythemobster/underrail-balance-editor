<p align="center">
  <img src="docs/editor-mark.svg" width="72" height="72" alt="">
</p>

<h1 align="center">Underrail Balance Editor</h1>

<p align="center">Tune Underrail's progression, combat, and economy from a Windows desktop app.</p>

<p align="center">
  <a href="https://github.com/larrythemobster/underrail-balance-editor/releases/download/v0.43-preview/UnderrailBalanceEditor-0.43-preview.zip"><strong>Download Windows ZIP</strong></a> ·
  <a href="#getting-started">Getting started</a> ·
  <a href="https://github.com/larrythemobster/underrail-balance-editor/releases/tag/v0.43-preview">Release notes</a>
</p>

<p align="center"><sub>0.43 preview · Windows x64 · Underrail 1.3.1.2</sub></p>

<p align="center">
  <img src="docs/editor-preview.png" width="900" alt="Character Progression page with original point values and individual Customize and Reset controls">
</p>

## Keep the fights. Tune what gets in the way.

Built for players who like DOMINATING's fights but would rather spend less time waiting for a merchant to restock. Change one setting or build a whole preset. Everything starts at the game's original values.

- Set starting points, level-up rewards, and how often you earn attributes, feats, and specialization points.
- Tune damage ranges, attack and reload costs, effective and maximum range, burst settings, and selected feat and psi effects. Weapon rules also apply to enemies using the same weapons.
- Raise enhancement slot limits to 5, allow extra sight and reloader combinations, and install attachments on weapons you already own.
- Adjust item weight, trade value, armor protection, and recipe requirements or quantities.
- Change prices, restock timing, cash, and purchase limits for individual merchants. Adjust selected loot stacks in newly generated containers.
- Set how strictly each map is policed on the Zone Management page, and set a minimum chance for random encounters.

The editor shows original values beside the settings you can change. Reset individual settings or export a preset to reuse later.

## Getting started

1. Back up your saves. Extract the **Windows ZIP** and open `UnderrailBalanceEditor.exe`.
2. Click **Prepare game copy** and select your Underrail installation. Setup checks the exact executable and downloads the mod loader into a separate copy. Your original installation stays untouched.
3. Click **Play with changes** once before customizing anything. At the main menu, close Underrail and click **Reload settings** to load the item and recipe lists.
4. Enable the values you want to change, click **Save changes**, and launch with **Play with changes**.

You need your own copy of the supported Underrail 1.3.1.2 build, internet access for setup, and room for a second copy of the game. The editor rejects other executable builds, even if the version number matches. See the [full setup guide](docs/client-guide.txt) for Steam setup and troubleshooting.

## Playing unmodded

Click **Play unmodded**, or launch your original copy normally. The editor does not edit save files, but both copies may use the same save folder. Use a separate test save. Turning the mod off does not undo points you've spent, trades you've made, or items the game has already generated.

## Project links

[Changelog](docs/changelog.md) | [Build and test](docs/development.md) · [Roadmap](docs/roadmap.md) · [Report a bug](https://github.com/larrythemobster/underrail-balance-editor/issues/new)

Engine tests cover native DOMINATING calculations. A full campaign and first-time setup on a clean storefront installation still need testing.

## License

Underrail Balance Editor is free software under the [GNU General Public License v3.0](LICENSE) (GPL-3.0-only). You can use, modify and redistribute it, including commercially. If you distribute a modified version, you must release its source under the same license.

The [NOTICE](NOTICE) file adds a GPL section 7 permission so the plugin can be combined with Underrail, which is proprietary. Underrail and third-party dependencies keep their own licenses. Releases up to 0.39 were published under the PolyForm Noncommercial License 1.0.0 and stay available under those terms.
