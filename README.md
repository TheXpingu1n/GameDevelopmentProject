<div align="center">

# 🏛️ Game Development Project

### A Unity stealth and rune-carving game

[![Unity](https://img.shields.io/badge/Unity-6000.3.25f1-222C37?logo=unity&logoColor=white)](https://unity.com/)
[![Render Pipeline](https://img.shields.io/badge/URP-Universal_Render_Pipeline-5C8DBC)](https://unity.com/srp/universal)
[![Platform](https://img.shields.io/badge/Game-First_Person-steelblue)](Assets/_Project/Scenes/MainGameplay.unity)

[Overview](#-overview) · [Features](#-features) · [Installation](#-prerequisites--installation) · [Usage](#-usage-examples) · [Structure](#-project-structure) · [Team Rules](#-team-git--unity-workflow-rules)

</div>

---

## 📖 Overview

> This repository contains a Unity 6 game project developed for the **Game Design and Implementation** course at **FCIS-ASU**.

It includes a first-person gameplay scene, a time-based day/night cycle, stealth and torch management, runic carving objectives, Roman officer patrol AI, and menu scenes.

The project uses Unity `6000.3.25f1`, the Universal Render Pipeline, Unity Input System, and NavMesh-based AI.

---

## ✨ Features

| System | Included gameplay |
| :--- | :--- |
| **Movement** | First-person movement, jumping, mouse look, and temporary look-back |
| **Stealth** | Cover-based hiding, torch control, and limited lamp oil |
| **Rune carving** | Timed power meter, chisel strikes, bind-rune partners, and stele integrity |
| **Strike feedback** | Clean-strike effects, cracking, over-strikes, and stele shattering |
| **Enemy AI** | Roman officer patrol, scanning, alert, and departure states using NavMesh |
| **World atmosphere** | Dynamic day/night lighting, fog, ambient values, skybox, and audio |
| **Menus** | Main menu, controls, pause, win, and lose scenes |
| **Scoring** | Score from remaining time, strikes, and lamp oil |
| **Content tools** | Unity Editor world-generation tools and sandbox scenes |

---

## 🧰 Prerequisites & Installation

### Prerequisites

- Unity Hub
- Unity Editor `6000.3.25f1`
- Git
- Git LFS

> The repository includes setup scripts for configuring Git LFS and Unity SmartMerge.

### 1. Clone the Repository

```bash
git clone https://github.com/TheXpingu1n/GameDevelopmentProject.git
cd GameDevelopmentProject
```

### 2. Run the Setup Script

On macOS or Linux:

```bash
chmod +x setup.sh
./setup.sh
```

On Windows, run `setup.bat`.

The scripts look for Unity under:

- macOS/Linux: `$HOME/Unity/Hub/Editor/`
- Windows: `C:\Program Files\Unity\Hub\Editor\`

They enable Git LFS, configure UnityYAMLMerge, and mark `ProjectSettings/ProjectVersion.txt` with `skip-worktree` locally.

### 3. Open in Unity

1. Open Unity Hub.
2. Choose **Add project from disk**.
3. Select the cloned `GameDevelopmentProject` folder.
4. Open it with Unity `6000.3.25f1`.
5. Open `Assets/_Project/Scenes/MainMenu.unity` or `Assets/_Project/Scenes/MainGameplay.unity`.

---

## 🎮 Usage Examples

### Play the Game

Open `Assets/_Project/Scenes/MainMenu.unity` and enter Play mode. The main menu can load the controls screen or `MainGameplay`. The gameplay scene is also registered directly in `ProjectSettings/EditorBuildSettings.asset`.

### Basic Controls

| Action | Input |
| --- | --- |
| Move | `W`, `A`, `S`, `D` |
| Look | Mouse |
| Jump | `Space` |
| Toggle torch | `E` |
| Look behind | Hold `Q` |
| Begin a chisel strike | Left mouse button |
| Confirm a power-meter strike | Left mouse button |
| Cancel a power-meter strike | Right mouse button |
| Pause | Pause menu input |

The player starts with nine chisel strikes and a limited lamp-oil supply. Entering an object tagged `Cover` activates hiding behavior; leaving the cover zone stops hiding. Hiding and torch use affect visibility and detection by the Roman officer.

### Stele Carving

Aim at an uncarved rune line and start a strike with the left mouse button. A power meter oscillates from `0` to `100`; click again to confirm the strike.

- Weak strikes below `45` consume a strike without carving.
- Over-strikes at `75` or above damage the stele.
- Wrong angles and missed rune targets damage the stele.
- Clean strikes at the correct angle carve the target line.
- A power value of `65` or above can also carve a configured bind-rune partner.
- Completing every rune line wins the gameplay objective.

### Inspecting the World-Generation Tools

Editor scripts in `Assets/_Project/Scripts/Editor/` provide world-building, mesh, and texture tools in Unity's Editor. Open the relevant sandbox scene under `Assets/_Project/Scenes/Sandboxes/` before experimenting.

---

## 🗂️ Project Structure

```text
Assets/
  _Project/
    Art/          Animations, audio, fonts, images, materials, and models
    Prefabs/      Reusable prop and UI prefabs
    Scenes/       Game scenes and experimental sandbox scenes
    Scripts/
      AI/         Roman officer patrol and detection behavior
      Editor/     World-building and generation Editor tools
      Enviroment/ Day/night and stele behavior
      Managers/   Scene flow and sound management
      Player/     First-person controller and HUD-related behavior
      UI/         Menus and UI helpers
Packages/         Unity package dependencies
ProjectSettings/  Unity project and build settings
HomePlays/        Course project description and submission documents
setup.sh          macOS/Linux Git LFS and SmartMerge setup
setup.bat         Windows Git LFS and SmartMerge setup
```

---

# 🤝 Team Git & Unity Workflow Rules

## 1. Scene & Prefab Architecture (Defense Layer 1)
- Do **not** build everything in a single monolithic scene. Work inside your assigned Additive Scene:
  - `Main_Environment.unity` -> Level geometry, props, lighting
  - `Main_Gameplay.unity` -> Player, enemies, AI, spawners
  - `Main_UI.unity` -> Menus, HUD, canvases
- Use `Assets/_Project/Scenes/Sandboxes/Test_<YourName>.unity` for isolated experiments, and save every completed object, enemy, or UI panel as a **Prefab** under `Assets/_Project/Prefabs/`.
- To run the full game in the Editor, open `Main_Master.unity` (it loads all three additive scenes automatically on Play).

## 2. Chat Lock Before Editing Shared Scenes (Defense Layer 2)
- Before modifying any `Main_*.unity` scene directly:
  1. Post in team chat: `"Locking Main_<SceneName> for 5 mins"`.
  2. Run `git pull --rebase origin main`.
  3. Place or update your Prefabs in the scene, press `Ctrl+S`, and push immediately:
     ```bash
     git add .
     git commit -m "feat: update Main_<SceneName> with <feature>"
     git push origin main
     ```
  4. Post in team chat: `"Unlocked Main_<SceneName>"`.

## 3. Daily Hygiene & Course Policy (Defense Layer 3)
- **Before opening Unity:** Always pull the latest changes (`git pull --rebase origin main` or **Fetch + Pull** in GitHub Desktop).
- **Before committing:** Always press `Ctrl+S` in Unity so `.unity` and `.prefab` changes serialize to disk.
- **Never force push:** `git push --force` is blocked on `main`.
- **Zero AI Policy:** No AI-generated code, assets, or documentation is permitted in this repository.
