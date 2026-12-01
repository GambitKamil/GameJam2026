# Characters v2: Prisoner 048, Guard, Cook

The models follow the sheets in `D:\GameJam2026\refs\charakters\*_view.png`. Everything is built by code, so rerun the build to apply any change.

**File:** `Characters_v2.blend`. It has three collections: `CH_Prisoner` (x=0), `CH_Guard` (x=+1.3) and `CH_Cook` (x=-1.3). Each rig plays its Idle clip by default.

## Rebuild / preview
```
blender -b --factory-startup -P build_all.py                       # everything -> Characters_v2.blend
set CHAR_ONLY=Prisoner & blender -b --factory-startup -P build_all.py   # one character (faster to iterate)
blender -b Characters_v2.blend -P render_preview.py -- Guard turn
blender -b Characters_v2.blend -P render_preview.py -- Guard anim AN_Guard_Patrol side 6
```
Renders go to `preview/<Char>/`. `sheet.py` stitches them into a strip.

## Files
- `kit.py`: the skeleton, the Skin-modifier body, the faceless head, clothing helpers, skinning and the Poser.
- `characters.py`: proportions, clothing and props for each character.
- `anims.py`: all clips as parameters. Cycles are functions of t, and the jump is a list of key poses.

## Rig
- The bone names follow Unity Humanoid: Hips, Spine, Chest, UpperChest, Neck, Head, Left/Right Shoulder, UpperArm, LowerArm, Hand, fingers ×3, UpperLeg, LowerLeg, Foot and Toes. `Root` sits at the floor.
- The legs use IK. `LeftFootIK`/`RightFootIK` move the ankle and drive the foot rotation, and `KneePole` aims the knee. These control bones are non-deform and are not exported with deform-only FBX settings. Bake the IK before exporting to the engine.
- The arms and spine are FK.
- Each character is one mesh `SK_<Char>`, skinned by bone heat with at most 4 influences per vertex. The clothing takes its weights from the body. The cap and hair are bound to `Head`. The apron skirt is mostly `Hips`, with some thigh weight.
- Props are separate objects parented to the `RightHand` bone: `PROP_Guard_Flashlight` (with a cold spot light), and `PROP_Cook_Ladle` and `PROP_Cook_Knife`. The knife is hidden by default; switch the props on and off in the engine.
- Size: about 39–43k triangles per character, because the body has subsurf 2. For the game this can be reduced to subsurf 1 (`SkinGraph.mesh`).

## Clips (30 fps, in place, no root motion, cycles loop seamlessly)
| Character | Clip | Frames |
|---|---|---|
| Prisoner | AN_Prisoner_Idle, Walk, Run, Sneak, Jump (one-shot) | 96, 32, 20, 44, 52 |
| Guard | AN_Guard_Idle (flashlight forward-down), Patrol, Alert (two-hand light sweep) | 96, 36, 72 |
| Cook | AN_Cook_Idle, Walk, Stir (ladle), Chop (knife) | 96, 36, 48, 24 |

All clips sit on NLA tracks (muted) and have a fake user. To play one, pick it in the Action Editor.

## Known issues for the animation pass
- During Chop the knife points inward toward the body; the hand twist needs work.
- The hands are generic: fingers spread at rest and the grips are rough.
- The walk has no follow-through on the arms or head yet.
- The jump is played in place. The air height is in the Hips, so the game controller must ignore it or take it out.
