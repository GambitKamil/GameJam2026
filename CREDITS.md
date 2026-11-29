# Credits

Всё, что взяли не сами: ассеты, шрифты, музыка, звуки, ИИ-инструменты. Записываем **сразу**, как добавили в проект, — перед сдачей отсюда делаются титры в игре и на itch.io. Каждый пишет только в раздел своей роли (так меньше конфликтов при `git pull`).

Формат строки: `- Что — автор / сервис — ссылка — лицензия — где в проекте`

## Design & UI

- Particle Pack — Kenney (Kenney Vleugels) — https://kenney.nl/assets/particle-pack — CC0 1.0 — circle_04, circle_05, dirt_01, smoke_01, and trace_04, converted to alpha textures for the prison drips, key impact, gate dust, freezer vapour, and ventilation sparks in `Assets/_Game/VFX/`
- Main and pause menu corridor loop — supplied by Ali as `Game_menu_video.mp4` — `Assets/_Game/UI/PauseMenu/`
- Liberation Sans — TextMesh Pro Essential Resources — SIL Open Font License, included in `Assets/_Game/UI/TextMesh Pro/Fonts/` — pause menu

- Service passage environment, night patrol, and flashlight effect — Codex (OpenAI) — https://openai.com/codex/ — built for this game with Unity primitives and the existing Cell art kit — `Assets/_Game/Art/ServicePassage/`, `Assets/_Game/Scenes/Sandbox/Corridor.unity`
- Cell style frame, modular environment kit, and procedural surfaces and lighting — Codex (OpenAI) — https://openai.com/codex/ — created for this project with Unity primitives and shaders — `Assets/_Game/Art/EnvironmentKit/`, `Assets/_Game/Scenes/Sandbox/Ali.unity`
- Cell character and environment polish, rounded meshes, and procedural canvas texture — Codex (OpenAI) — https://openai.com/codex/ — created for this project in Unity — `Assets/_Game/Art/EnvironmentKit/`
- Rat model and color palette — Overaction Game Studio — https://overactiongames.itch.io/free-cartoon-low-poly-rat-pack — CC0 1.0 — gray variant adapted to the Cell mouse's head and tail animation
- Horror Metal 09 — Screaming Brain Studios — https://screamingbrainstudios.itch.io/horror-texture-pack — CC0 1.0 — rust detail for Cell doors, grille, and table
- Rough Block Wall — Rob Tuytel / Poly Haven — https://polyhaven.com/a/rough_block_wall — CC0 1.0 — cropped stone details for the Cell masonry materials
- Tool Cart — Savva Zakharov / Poly Haven — https://polyhaven.com/a/tool_cart — CC0 1.0 — simplified maintenance cart for the Cell exit area and reusable prefab

## Gameplay, levels & story

- Universal Animation Library (Standard) - Quaternius - https://quaternius.itch.io/universal-animation-library - CC0 1.0 - `Assets/_Game/Prefabs/Gameplay/CellAnimation/`

- Cell prototype logic, layout, and English prompts — Codex (OpenAI) — https://openai.com/codex/ — AI-assisted, created for this project — `Assets/_Game/Scripts/Gameplay/`, `Assets/_Game/Scenes/Levels/Cell.unity`
- Prisoner character model, rig, textures and animations — made in Blender with AI assistance (Claude, Anthropic) — https://claude.com/claude-code — created for this project — `Assets/_Game/Art/Characters/Prisoner/`, `Assets/_Game/Animations/Prisoner/`


## Systems, audio & build

- Boots and sneakers on concrete — sturmankin / Freesound — https://freesound.org/people/sturmankin/sounds/272253/ and https://freesound.org/people/sturmankin/sounds/272259/ — CC0 1.0 — edited into four guard and four prisoner footsteps
- Key jingle drop with echo — T.I.B / Freesound — https://freesound.org/people/T.I.B/sounds/788706/ — CC0 1.0 — Cell key impact
- Keys (drop) — Spookytwigg / Freesound — https://freesound.org/people/Spookytwigg/sounds/433675/ — CC0 1.0 — Cell key rattle when the rope catches the keys
- Scraping Stone — dslrguide / Freesound — https://freesound.org/people/dslrguide/sounds/321488/ — CC0 1.0 — Cell keys sliding along the floor
- Door, metal grate lock and unlock — colinpoh / Freesound — https://freesound.org/people/colinpoh/sounds/146348/ — CC0 1.0 — Cell grate unlock and Corridor pressure plate click
- Industrial metal door opening — pagancow / Freesound — https://freesound.org/people/pagancow/sounds/15315/ — CC0 1.0 — Cell exit and passage door
- Locking cell's door 2 — bruno.auzet / Freesound — https://freesound.org/people/bruno.auzet/sounds/661642/ — CC0 1.0 — passage door closing
- Rolling metal cart — AcousticEel / Freesound — https://freesound.org/people/AcousticEel/sounds/877756/ — CC0 1.0 — loop for the Corridor cart
- Electric shutter opening and closing — Joseph Sardin / BigSoundBank — https://bigsoundbank.com/electric-shutter-opening-s1498.html and https://bigsoundbank.com/electric-shutter-closing-s1497.html — CC0 1.0 — Corridor gate motor
- Rat gnawing a rusk — Zabuhailo / Freesound — https://freesound.org/people/Zabuhailo/sounds/143250/ — CC0 1.0 — Cell mouse eating bread
- Room Tone, Deep Ventilation — Kinoton / Freesound — https://freesound.org/people/Kinoton/sounds/503255/ — CC0 1.0 — loop for Cell and Corridor
- Cave dripping water — mentos987 / Freesound — https://freesound.org/people/mentos987/sounds/818888/ — CC0 1.0 — Cell, Corridor, and menu background drips
- Drone Loop (Fixed) — Fission9 / Freesound — https://freesound.org/people/Fission9/sounds/567220/ — CC0 1.0 — Cell and Corridor tension bed
- Metallic Horror Riser FX — eldiariosonoro_ / Freesound — https://freesound.org/people/eldiariosonoro_/sounds/545798/ — CC0 1.0 — shortened for the Corridor detection meter
- Electric Sparks — kev_durr / Freesound — https://freesound.org/people/kev_durr/sounds/396470/ — CC0 1.0 — lamp crackle in the menu background video
- ratSqueak — Zabuhailo / Freesound — https://freesound.org/people/Zabuhailo/sounds/143125/ — CC0 1.0 — rat calls in the menu background video
- AMBLM wind interior howling soft — LudwigMueller / Freesound — https://freesound.org/people/LudwigMueller/sounds/202518/ — CC0 1.0 — wind in the menu background video
- Menu tension music and interaction tones — Codex (OpenAI) — https://openai.com/codex/ — synthesized for this project



## AI tools

- Claude (Anthropic) — помощь с кодом и организацией проекта
- Codex (OpenAI) — помощь с кодом
