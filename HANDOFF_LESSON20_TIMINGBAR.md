# Handoff: Lesson 20 Timing Bar (UI only)

Scene: **Assets/Scenes/Dev Test.unity** (do NOT touch other scenes, do NOT run the Homebound/Build All GDD Scenes menu).
**Do NOT edit any scripts.** The student is writing BattleManager.cs by hand.

## Build
1. Duplicate `Canvas/BattleUI/PartyPanel/CourageBar` (Slider, handle already removed).
2. Rename the copy to **TimingBar** and make it a direct child of **BattleUI** (not PartyPanel).
3. RectTransform: anchor and pivot **bottom-center** (anchorMin = anchorMax = (0.5, 0), pivot (0.5, 0.5)), anchoredPosition **(0, 220)**, size **500 x 30**.
4. Slider: Min 0, Max 1, Value 0, **Interactable off**, no handle.
5. Fill image color: orange/yellow, e.g. **#FFB830**. Background darker grey so the fill is easy to read.
6. Add a thin **sweet-spot marker**: a child Image named **SweetSpot** on TimingBar, anchors X 0.8 to 1.0, Y 0 to 1 (stretch), offsets 0, color white at about 25% alpha, Raycast Target off. It must be drawn above the background but can be under the fill.
7. Set **TimingBar inactive** (unticked) in the scene.
8. If `BattleManager` already has a field `timingBar` (Slider) and the scripts compile, drag TimingBar into it. If the field does not exist yet, skip this step and say so.
9. Save the scene.

## Verify
- TimingBar is under BattleUI, inactive, 500x30 at (0,220) bottom-center.
- Play mode is not needed.

## Commit
Commit only the scene (and this file) with message:
`Lesson 20 part 1: timing bar UI (Claude Code)`
Do not commit or change scripts.
