# Team Git & Unity Workflow Rules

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
- **Zero AI Policy:** No AI-generated code, assets, or documentation is permitted in this repository[cite: 3].