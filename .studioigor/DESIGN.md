# Design — Escape

A living document. Changes after playtests — with a line in "Changelog".

## Mechanics
<!-- Statuses: idea → spec → gym → playtest → locked, or cut. tier: mvp — needed
for the vertical slice; full — later. Before a mechanic — research research/mech-<id>.md. -->
| id | mechanic | tier | pillar | status | scene | notes |
|---|---|---|---|---|---|---|

## Game designer ideas
<!-- references/gamedesigner.md. Statuses: proposed → approved → M## | rejected (why) | deferred.
Do not propose rejected ideas again. Do not implement unapproved ones. -->
| id | idea | why it's fun | cost S/M/L | point (phase) | status |
|---|---|---|---|---|---|

## Content
<!-- phase 8 (references/production.md): one line per unit. Statuses: sketch → blockout → art → final. -->
| id | new | signature moment | difficulty 1–10 | axes of difference from the neighbor | story beat | status |
|---|---|---|---|---|---|---|

## Progression and meta
- 

## Economy
<!-- resource: sources → sinks, rate (a guess is fine) -->
- 

## Difficulty
- philosophy: 
- axes: 

## Mechanic specs
<!-- ### M01 — Name
what · why (pillar) · controls · rules · parameters (in data files) ·
acceptance criteria · "feel" (targets) · research: research/mech-M01.md -->

## Changelog
| date | what | why |
|---|---|---|

## Stage: body weight (visual layer, no gameplay change)
- PrisonerWeight (model root): foot IK on steps/ramps + pelvis drop, torso lean from acceleration/speed, landing dip by fall speed.
- SideViewPlayer acceleration/braking exposed (defaults 15/24 = unchanged behaviour).
- Gym: Scenes/Sandbox/FeelGym.unity (copy of Kitchen_Ventilation: run + jump), course of 15/30 cm steps and a ramp at the start; F2 = live tuning panel (editor/dev builds only).
- Acceptance: feet do not float or sink on steps/ramp; start and stop read as a heavy body (lean in, lean back); hard landing visibly dips; no foot sliding in walk/run.
