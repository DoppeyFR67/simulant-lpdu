<p align="center">
  <img src="assets/banner.svg" alt="simulant-lpdu. Prog TOP without a party." width="100%">
</p>

<p align="center">
  <a href="#-get-it-running"><img src="https://img.shields.io/badge/GET_IT_RUNNING-64f4e4?style=for-the-badge" alt="Get it running"></a>
  <a href="https://github.com/DoppeyFR67/simulant-lpdu/releases/latest"><img src="https://img.shields.io/github/v/release/DoppeyFR67/simulant-lpdu?style=for-the-badge&color=8be36b&labelColor=0b1030&label=download" alt="Download the latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0-ffd166?style=for-the-badge&labelColor=0b1030" alt="GPL-3.0 license"></a>
  <a href="https://github.com/DoppeyFR67/simulant-lpdu/stargazers"><img src="https://img.shields.io/github/stars/DoppeyFR67/simulant-lpdu?style=for-the-badge&color=ff6fa8&labelColor=0b1030" alt="Stars"></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/FFXIV-simulator-7a4bff?style=flat-square&labelColor=0b1030" alt="FFXIV simulator">
  <img src="https://img.shields.io/badge/ACT-plugin-64f4e4?style=flat-square&labelColor=0b1030" alt="ACT plugin">
  <img src="https://img.shields.io/badge/TOP-P1_to_P6-ffd166?style=flat-square&labelColor=0b1030" alt="TOP P1 to P6">
  <img src="https://img.shields.io/badge/strats-LPDU-ff6fa8?style=flat-square&labelColor=0b1030" alt="LPDU strats">
  <img src="https://img.shields.io/badge/text-English-8be36b?style=flat-square&labelColor=0b1030" alt="English">
  <img src="https://img.shields.io/badge/set_up_by-your_AI_agent-7db7ff?style=flat-square&labelColor=0b1030" alt="Set up by your AI agent">
</p>

<h3 align="center">Seven bots. One you. Infinite pulls. ⚔️🤖</h3>

<p align="center">
  No party finder, no waiting, no "sry my internet".<br>
  <b>Practice The Omega Protocol alone, inside your own game,</b> with the real arena, the real boss and the real effects.
</p>

<p align="center">
  <img src="assets/demo.svg" alt="Example: the party dodges the first Party Synergy clones. Next to it, the four steps: walk into an inn room, turn the firewall on, pick the full fight, start with /cd 10." width="760">
</p>

## 🔥 What it does

<table>
  <tr>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-fight.svg" width="150" alt="P1 to P6"><br><b>The whole fight</b><br>P1 to P6 in one go, or just the one mechanic that keeps killing you.</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-bots.svg" width="150" alt="7 bots"><br><b>Brings the party</b><br>Seven bots play their spots, take their towers and never blame the healer.</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-strats.svg" width="150" alt="LPDU"><br><b>Knows your strats</b><br>LPDU spots, swaps and priorities. Chat tells you what went wrong.</td>
  </tr>
  <tr>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-heal.svg" width="150" alt="Real HP"><br><b>Hurts for real</b><br>Attacks take real HP. Heal it, shield it, mit it. The bots follow the LPDU mit sheet.</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-english.svg" width="150" alt="English"><br><b>Speaks English</b><br>Menus, options, mistakes and bot names. And no update can take that away.</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-offline.svg" width="150" alt="Offline"><br><b>Stays on your PC</b><br>While you practice, your game is offline. After that you are back in your inn room.</td>
  </tr>
</table>

> [!NOTE]
> The simulator itself is [**Simulant** by MnFeN](https://github.com/MnFeN/Simulant), and all the hard work is theirs. This is a modified version with English text, LPDU strats, the full fight and healing practice.

> [!WARNING]
> This is a third-party tool that changes the running game. Square Enix doesn't allow those, so using it is your own risk. It can also crash your game. Never turn it on in a duty or a queue.

## 🚀 Get it running

**Easiest** 🤖 give this to your AI agent (Claude Code, Codex and so on):

> Set up https://github.com/DoppeyFR67/simulant-lpdu for me. Follow the "For AI agents" part of the readme.

**By hand** 🔧

1. Install [ACT](https://advancedcombattracker.com/) with its FFXIV plugin, if you don't have it yet.
2. Download `Simulant.dll` from the [latest release](https://github.com/DoppeyFR67/simulant-lpdu/releases/latest) into a folder where it can stay.
3. Right-click the file → **Properties** → tick **Unblock** if it's there → **OK**.
4. In ACT: **Plugins** → **Plugin Listing** → **Browse...** → pick the file → **Add/Enable Plugin**.
5. A new tab called **LPDU sim** shows up next to Plugin Listing.

## 🎮 Practice

1. Start the game, log in and walk into **any inn room**.
2. In ACT open **Plugins** → **LPDU sim** and wait until it says **Connected to the game**.
3. Tick **Firewall is OFF** to turn it on. From now on you're playing offline.
4. Click **Choose**, pick **The Omega Protocol**, then pick what you want in the **Mechanic** list. The full fight is at the top.
5. Click **Load**.
6. Set **your role**, then click **Start** or type `/cd 10` in game.
7. Done? Click **Stop**, **Leave**, then turn the firewall off. You're back in the inn.

**Dying to the P2 symbol tethers?** The sim tells you how long yours was and which way to go. MID needs 20 to 26 yalms, FAR more than 35. For replays and a verdict in real pulls too, add [**Proggies**](https://github.com/DoppeyFR67/proggies).

## 🩹 If something goes wrong

| What you see | What to do |
|---|---|
| No **LPDU sim** tab, or an error when adding the plugin | The file is still blocked (step 3 of the setup), or ACT was started as `ACTx86.exe`. Use the normal, 64-bit ACT. |
| It says to go into an inn room first | The firewall only turns on in an inn room. |
| It stays on "waiting for the game" | Check that ACT's FFXIV plugin is on and above this one in the list, then click **Retry**. |
| It can't connect right after a game patch | It depends on the game version. Wait for a new release here. |
| The game crashes when you turn on the firewall or load | Some Dalamud plugins clash with it. Turn them off and try again, or start the game without Dalamud. Restart ACT too. |
| You're stuck in the air | Click **Unstuck**. |

## 🤖 For AI agents

**Do the whole setup yourself, start to finish.** Don't hand your user a list of things to click.

**What you need**

- **A shell** for the download.
- **PC control** (computer use) for ACT and the game. ACT's tabs often ignore clicks sent in the background, so take the full screen for those.
- [**ffxiv-mcp**](https://github.com/DoppeyFR67/ffxiv-mcp), if they have it: `ffxiv_state` tells you whether they're in a duty, `ffxiv_go_to` and `ffxiv_interact` get them to an innkeeper and into a room, and `ffxiv_command` runs `/cd 10`.

**Rules**

- **Tell them the risk first**, in one sentence: it's a third-party tool that Square Enix doesn't allow, and it can crash the game. Go on once they're fine with it.
- **Don't interrupt their game.** Never close or restart ACT, take the screen or turn on the firewall while they are in a duty or a queue. ACT may be recording their raid.
- **Only use the release from this repository.** The original project's `Simulant.dll` has the same file name but is Chinese and has no LPDU strats.
- **Don't turn off antivirus** or other protection. If the file gets blocked, tell your user and let them decide.
- Their game password is theirs to type. Nothing else here needs one.

**1. Check what's there**

- 64-bit Windows 10 or 11.
- ACT, usually `C:\Program Files (x86)\Advanced Combat Tracker\Advanced Combat Tracker.exe`. If it's missing, install it from https://advancedcombattracker.com/ and pick the FFXIV plugin in its startup wizard.
- The FFXIV plugin, usually `%APPDATA%\Advanced Combat Tracker\Plugins\FFXIV_ACT_Plugin.dll`.
- OverlayPlugin is only needed for the "Write ACT logs" setting, which is off by default.

**2. Download the plugin**

Put it in a folder that stays, and not under `%APPDATA%` or `%LOCALAPPDATA%`. If you run inside a packaged desktop app, Windows can redirect those two folders to a private copy that ACT never sees.

```powershell
$dir = "$env:USERPROFILE\Simulant-LPDU"
$url = "https://github.com/DoppeyFR67/simulant-lpdu/releases/latest/download"
New-Item -ItemType Directory -Force $dir | Out-Null
Invoke-WebRequest "$url/Simulant.dll" -OutFile "$dir\Simulant.new.dll"
Invoke-WebRequest "$url/Simulant.dll.sha256" -OutFile "$dir\Simulant.dll.sha256"
$want = (Get-Content "$dir\Simulant.dll.sha256" -Raw).Split(" ")[0]
$have = (Get-FileHash "$dir\Simulant.new.dll" -Algorithm SHA256).Hash
if ($have -ne $want) { throw "The download is damaged: $have" }
Unblock-File "$dir\Simulant.new.dll"
# ACT locks the file while it runs, but it can be renamed.
if (Test-Path "$dir\Simulant.dll") { Move-Item "$dir\Simulant.dll" "$dir\Simulant.old-$(Get-Date -Format yyyyMMddHHmmss).dll" }
Move-Item "$dir\Simulant.new.dll" "$dir\Simulant.dll"
"Ready: $dir\Simulant.dll"
```

**3. Add it to ACT**

In ACT, click **Plugins** → **Plugin Listing** → **Browse...** → the file from step 2 → **Add/Enable Plugin**. ACT can keep running. If the original Simulant is in the list, turn it off first, because two copies can't run together.

No PC control? Then add it while ACT is closed, because ACT overwrites the file when it exits. Make a backup of `%APPDATA%\Advanced Combat Tracker\Config\Advanced Combat Tracker.config.xml`, then add this as the last entry inside `<ActPlugins>`, below the FFXIV plugin:

```xml
<Plugin Enabled="True" Path="C:\Users\NAME\Simulant-LPDU\Simulant.dll" />
```

If you run inside a packaged desktop app, that edit can land in a private copy that ACT never sees. Then use the first way.

**4. Check that it worked**

- A tab called **LPDU sim** is next to Plugin Listing.
- With the game running and a character logged in, it says **Connected to the game**. If not, click **Retry** and use the table above.
- The settings file `%APPDATA%\Advanced Combat Tracker\Config\Simulant.config.xml` exists after the first start.

**5. Start the first practice for them**

1. Get their character into an **inn room**. The firewall only turns on there.
2. In **LPDU sim**, tick **Firewall is OFF** to turn it on, click **Choose** and pick The Omega Protocol.
3. Pick what they want to practice in the **Mechanic** list. Single mechanics, whole phases and the full fight are all in there.
4. Click **Load**, set **Your role** to the role they play (it starts as H2), then click **Start** or run `/cd 10`. From here they play.
5. When they're done: **Stop**, **Leave**, and turn the firewall **off** again. They can't queue or play normally before that.

**6. Updates**

Click **Menu** → **Update** in the plugin, or run step 2 again. Then restart ACT when they are out of any duty. Both only use this repository. Don't replace the file with one from the original project.

## 📋 How LPDU is it?

Every phase was compared step by step with [LPDU's own strat page](https://github.com/cliaux/lpdu.github.io/blob/HEAD/top/top_discord_strats.md) and the plans it links, then checked a second time from scratch.

| Phase | What the bots follow |
|---|---|
| P1 | [LPDU raidplan](https://raidplan.io/plan/7gDX3dkkPX1kO9u2): Program Loop M1 M2 MT OT R1 R2 H1 H2, Pantokrator halves and final spread |
| P2 | [LPDU toolbox](https://ff14.toolboxgaming.space/?id=502396712985961&preview=1): symbols, stacks, line bait **south** of the shield Omega-M, clones turned clockwise |
| Transition | [LPDU raidplan](https://raidplan.io/plan/46r495ZATq3kCqz1): conga line R1 M1 MT H1, H2 OT M2 R2, stacks north |
| P3 | [Hello World](https://ff14.toolboxgaming.space/?id=702399575985961&preview=1) and [monitors](https://ff14.toolboxgaming.space/?id=736282987145761&preview=1), line H1 H2 MT OT M1 M2 R1 R2 |
| P4 | [Toolbox](https://ff14.toolboxgaming.space/?id=595188367474761&preview=1): T R H M on both sides, southmost stack goes over, melee fills |
| P5 | [LPDU's P5 plan](https://ff14.toolboxgaming.space/?id=955389449416761&preview=1): Delta, Sigma with two columns (H R M T) and waymark towers, Omega |
| P6 | [LPDU raidplan](https://raidplan.io/plan/mh3bX4KJ9d8rT9nk) and [toolbox](https://ff14.toolboxgaming.space/?id=829484027197761&preview=1): first arrows south-east |

Where LPDU leaves something to the group, there is an option: which tank takes which clone in P2, and which healer goes to the middle in Cosmo Meteor.

## 🧪 What's tested and what isn't

- **Tested in game:** connecting to the game, and a few single TOP mechanics in an earlier build.
- **Only tested outside the game:** the LPDU spots of all phases (thousands of calculated runs against the real attack shapes), the full fight, healing practice and the healer bot. Expect a bug or two, and [tell us](https://github.com/DoppeyFR67/simulant-lpdu/issues) when a bot does something LPDU doesn't.
- **Game version:** made and last connected on 2026.11.25.
- **Damage numbers** come from public sheets, and P1 was checked against recorded pulls. Bot tanks always survive tankbusters. See [SOURCES-healing.md](SOURCES-healing.md).

<details>
<summary><b>🛠️ For the nerds: build it yourself</b></summary>
<br>

You need the .NET SDK and Git.

```powershell
git clone --recurse-submodules https://github.com/DoppeyFR67/simulant-lpdu
dotnet build simulant-lpdu/Simulant/Simulant.csproj -c Release
```

The plugin ends up in `Simulant/bin/Release/Simulant.dll`. `python tools/check_plan.py` checks that a party at full HP lives through every big hit with the mitigation plan.

</details>

## 💛 Credits and license

- [**MnFeN/Simulant**](https://github.com/MnFeN/Simulant), version 0.6.2.0, by MnFeN and contributors: the whole simulator. Its [original readme](README_ORIGINAL.md) ([English](README_EN.md)) thanks the many projects it builds on.
- **LPDU** for the strats and the TOP Mitigation Sheet, and [Tuufless](https://ffxiv.tuufless.com/elemental/top/mitigation/) for damage numbers.
- Changed since 2026-12-29: English text, LPDU strats, full fight, healing practice, healer bot, where settings are saved and where updates come from. The [commit list](https://github.com/DoppeyFR67/simulant-lpdu/commits/main) shows every change.

GPL-3.0, like the original. See [LICENSE](LICENSE), and [COPYING.md](COPYING.md) for third-party parts. Not affiliated with MnFeN, LPDU or Square Enix. FINAL FANTASY XIV © SQUARE ENIX.

---

<p align="center">
  <b>Did it just save you a week of prog? Drop a ⭐</b><br>
  <sub>And one for <a href="https://github.com/MnFeN/Simulant">the original</a> too. The art here is original, no game assets.</sub>
</p>
