# Research: environment and visual stack (2026-12-01)

Sources: docs.unity3d.com/Manual/com.unity.postprocessing.html (6000.3), docs.unity3d.com/6000.1/Documentation/Manual/PostProcessingOverview.html, docs.unity3d.com/ScriptReference/MonoBehaviour.OnAnimatorIK.html, discussions.unity.com/t/solved-mecanim-humanoid-placing-feet-on-the-ground/595137

- Built-in RP has no post-processing by default; Unity points to Post Processing v2. For 6000.3 the released package is com.unity.postprocessing 3.5.1.
- Built-in RP is deprecated in 6000.6+, supported through the 6.7 LTS — fine for this project, do not migrate now.
- OnAnimatorIK works only for Humanoid avatars. Prisoner_Final.fbx is Humanoid (animationType 3) → foot/hand IK and Mixamo retargeting are available.
- Foot IK pitfall: reset/match the IK position before setting the new one, or the foot sticks; weight from curves or from grounded raycast distance.
- Installed already: Unity 6000.3.29f1, Blender 5.2, CoplayDev unity-mcp (package in manifest; server must run in the opened project).

What it changes: PPv2 added as the single new package; IK done in our own small component on the Animator (no paid assets).
