# Decisions

One line = one decision. `by`: user — the user decided; agent — the agent decided on its own
(the user chose "you decide" or the question wasn't worth their time). A cancelled
decision is not deleted: a new line says "replaces #N".

| # | date | phase | decision | options | by | why |
|---|---|---|---|---|---|---|
| 1 | 2026-12-01 | 0 | base: gameplay/corridor-collapse (443e51a), branch studioigor; no push | — | user | full route Cell-Corridor-Kitchen-Ventilation, matches submitted build |
| 2 | 2026-12-01 | 0 | stage scope: visuals, atmosphere, audio, character animation/IK, controls feel, camera only; no changes to puzzles, interaction logic or room layout; new levels later | — | user | user brief 2026-12-01 |
| 3 | 2026-12-01 | 0 | style direction: Concrete & Fog — matte untextured forms, cool grey palette, layered depth fog, one hard key light with shafts per room, orange 048 jumpsuit is the only saturated accent | Concrete & Fog / Sodium Night / Surveillance Cam | user | picked from 3 directions; refs are mood only, not copied |
| 4 | 2026-12-01 | 4 | post-processing: add com.unity.postprocessing (PPv2) — the only new package; stay on Built-in RP | — | agent | official BiRP post for 6000.3; URP migration would break all materials |
| 5 | 2026-12-01 | 4 | look-dev on Cell: PPv2 shared profile Art/Look/ConcreteFog_Post.asset, matte concrete on all Weathered Surface materials, green lights → cool white, haze card + dust beam; tool: Scripts/Editor/ConcreteFogLook.cs | — | agent | art bible Concrete & Fog; one tool applies the look to every level |
| 6 | 2026-12-01 | 4 | look-dev approved: Concrete & Fog as built in Cell; roll out to all levels | — | user | user: 'Так, раскатывай' |
| 7 | 2026-12-01 | 4 | robe 048 readability: subtle self-emission (albedo as emission, 0.16/0.085/0.045) + grading saturation -10 instead of -22 | — | agent | hero lost in dark vent start; robe is the only warm accent per art bible |
| 8 | 2026-12-01 | 4 | body weight as a separate visual component PrisonerWeight + FeelGym with F2 tuning panel | — | agent | user brief: heavy, alive body; keep gameplay logic intact |
| 9 | 2026-12-01 | 4 | audio: CC0 recordings replace synth placeholders (VentilationAudio falls back to synth), level music beds Corridor/Kitchen/Ventilation, Cell left without music, per-level reverb zone on the listener | — | agent | user said 'делай звук'; real recordings and a room sound give the biggest jump; music choice is the user's taste to confirm at playtest |
| 10 | 2026-12-01 | 4 | hero redesign: faceless stylised adult prisoner 048 — small shaved head, long limbs, baggy orange robe, slip-ons, matte untextured forms | — | user | visual overhaul stage; reads as a silhouette in the dark |
| 11 | 2026-12-01 | 4 | NPC style: faceless uniform — tall broad wardens in long dark rubberised coats, peaked caps low, round reflective goggles; cook with apron, hairnet, half-mask | — | user | people as a function of the system; same style as the hero, bigger and heavier |
| 12 | 2026-12-01 | 4 | look-dev room: Corridor; atmosphere kit: far prison backdrop with sweeping searchlights, background motion (silhouette columns, conveyor, signal lamp), particles and steam, foreground parallax layer | — | user | longest depth, reference scene |
| 13 | 2026-12-01 | 4 | Corridor look-dev approved: depth layers (barred window bays, lit-pane lower hall, background procession, foreground silhouettes, window light with bar shadows, dust) | — | user | user: «да» |
| 14 | 2026-12-01 | 4 | character look follows the user's own designs (refs/charakters): pale mannequin heads; prisoner in orange collared jumpsuit with placket, white 048 on the back, black boots; cook in dark rolled-sleeve shirt and long dirty apron; guard in black uniform, cap, duty belt, flashlight. Supersedes the robe/goggles idea of #10-#11; keep existing skeletons | — | user | user supplied character sheets |
| 15 | 2026-12-01 | 4 | depth rollout: Corridor cell-block stretch gets 2 barred windows onto the hall (collider walls keep colliders); Kitchen gets high windows with yard and searchlights, no foreground; Ventilation unchanged (walls dressed edge to edge); my Prisoner048 skin removed from Corridor, user will supply characters | — | agent | user: 'improve the game further', characters will come from the user |
| 16 | 2026-12-02 | 4 | corridor guard: no suspicion ring; ~1 s in the torch and he runs the prisoner down (4.6 m/s), 3 baton blows, black screen with no caption, back at the last save (level start or held gate); GAME OVER caption removed from all defeats | — | user | user request 2026-12-02 |
