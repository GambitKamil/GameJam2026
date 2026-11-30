# Technology — Escape

ENGINE: unity
ENGINE VERSION: 6000.3.29f1
DIMENSION: 3D
LANGUAGE: C#
PLATFORMS: Windows (itch.io)

## Decision
- context: существующая игра джема, Built-in RP, uGUI + TMP, старый Input Manager.
- options: остаться на Built-in / перейти на URP.
- choice and why: остаёмся на Built-in RP — смена конвейера ломает все материалы и шейдеры 4 уровней, а этап не про это. Постобработка — Post Processing Stack v2 (com.unity.postprocessing 3.5.x, официально для 6000.3).
- consequences: нет объёмного света «из коробки» — лучи делаем мешами с шейдером дымки; туман — встроенный + карточки тумана по слоям.

## Budgets
60 fps на 1080p на средней видеокарте; ≤4 пикселя-света на объект; тени только у ключевых источников.

## Project structure
`Assets/_Game/{Art,Audio,Animations,Prefabs,Scenes/Levels,Scripts/{Core,Gameplay,UI,Ventilation,Sewer}}`
