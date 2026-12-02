# Credits

Всё, что взяли не сами: ассеты, шрифты, музыка, звуки, ИИ-инструменты. Записываем **сразу**, как добавили в проект, — перед сдачей отсюда делаются титры в игре и на itch.io. Каждый пишет только в раздел своей роли (так меньше конфликтов при `git pull`).

Формат строки: `- Что — автор / сервис — ссылка — лицензия — где в проекте`

## Design & UI

- Main and pause menu corridor loop — supplied by Ali as `Game_menu_video.mp4` — `Assets/_Game/UI/PauseMenu/`
- Liberation Sans — TextMesh Pro Essential Resources — SIL Open Font License, included in `Assets/_Game/UI/TextMesh Pro/Fonts/` — pause menu
- Controls (d-pad) menu icon — supplied by Magomedkamil as `refs/kontrols.png` (source to confirm before release) — recoloured white and tinted in game — `Assets/_Game/Art/UI/Resources/MenuIcons/Controls.png`
- Play, Settings, Main Menu and Back menu icons, button plate and ring — drawn for this game (Python/PIL) in the same outline style — `Assets/_Game/Art/UI/Resources/MenuIcons/`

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
- Facility Failure Alarm, Reverb — Fronbondi_Skegs / Pixabay — https://pixabay.com/sound-effects/technology-sfx-facility-failure-alarm-reverb-sound-effect-seamless-loop-478466/ — Pixabay Content License — remixed with relay clicks, corridor reflections and pauses for the collapse alarm
- Electric Sparks — kev_durr / Freesound — https://freesound.org/people/kev_durr/sounds/396470/ — CC0 1.0 — lamp crackle in the menu background video
- ratSqueak — Zabuhailo / Freesound — https://freesound.org/people/Zabuhailo/sounds/143125/ — CC0 1.0 — rat calls in the menu background video
- AMBLM wind interior howling soft — LudwigMueller / Freesound — https://freesound.org/people/LudwigMueller/sounds/202518/ — CC0 1.0 — wind in the menu background video
- Menu tension music and interaction tones — Codex (OpenAI) — https://openai.com/codex/ — synthesized for this project
- Insistent: background loop — yd / OpenGameArt — https://opengameart.org/content/insistent-background-loop — CC0 1.0 — Corridor music bed `Assets/_Game/Audio/Music/Levels/CorridorTension.ogg`
- Factory ambiance — yd / OpenGameArt — https://opengameart.org/content/factory-ambiance — CC0 1.0 — Kitchen music bed `KitchenFactory.ogg`
- Claimed by the Void — vitalezzz (samples by tricksntraps) / OpenGameArt — https://opengameart.org/node/173697 — CC0 1.0 — Ventilation music bed `VentilationVoid.ogg`
- Steam release sounds — bart / OpenGameArt — https://opengameart.org/content/steam-release-sounds — CC0 1.0 — steam vent hisses `CueClips/Steam`
- Steam boiler sound loop — bart / OpenGameArt — https://opengameart.org/content/steam-boiler-sound-loop — CC0 1.0 — ventilation and extractor drone `CueClips/VentDrone`
- 30 CC0 SFX loops — rubberduck / OpenGameArt — https://opengameart.org/content/30-cc0-sfx-loops — CC0 1.0 — boiling pots and steam loop `CueClips/Boil`, `CueClips/SteamLoop`
- 100 CC0 SFX #2 — rubberduck / OpenGameArt — https://opengameart.org/content/100-cc0-sfx-2 — CC0 1.0 — metal clinks, water loops, sewer drone `CueClips/Clink`, `Lapping`, `WaterRush`, `SewerDrone`
- 100 CC0 SFX — rubberduck / OpenGameArt — https://opengameart.org/content/100-cc0-sfx — CC0 1.0 — splashes and bangs `CueClips/Splash`, `CueClips/Bang`
- Sirens and alarm noise — OpenGameArt — https://opengameart.org/content/sirens-and-alarm-noise — CC0 1.0 — alarm siren loop `CueClips/Siren`
- Electric buzz — OpenGameArt — https://opengameart.org/content/electric-buzz — CC0 1.0 — lamp flicker and sparks `CueClips/Flicker`
- Thwack Sounds — Jordan Irwin (AntumDeluge) / OpenGameArt — https://opengameart.org/content/thwack-sounds — CC0 1.0 — layered with the prisoner steps into the landing thud `PrisonSfx/Landing`



## AI tools

- Claude (Anthropic) — помощь с кодом и организацией проекта
- Codex (OpenAI) — помощь с кодом
