# NeoRunner

Проект Unity 6000.5.9f1. Основная сцена — Assets/Scenes/SampleScene.unity.

## Сборка Windows x64

В открытом редакторе выйди из Play Mode, сохрани сцену и выбери **Tools → Surface → Build Windows x64**.

Для сборки без интерфейса закрой проект в Unity и запусти **Build-Windows.cmd**. Скрипт читает версию Unity из ProjectSettings/ProjectVersion.txt. При нестандартной установке передай путь первым аргументом или задай переменную UNITY_EDITOR.

~~~bat
Build-Windows.cmd "D:\Unity\6000.5.9f1\Editor\Unity.exe"
~~~

Результат — Builds/Windows/NeoRunner.exe. Для передачи игры скопируй всю папку Windows вместе с соседними файлами и каталогом данных. Журнал командной сборки — Logs/Build-Windows.log.

Документация находится в Docs. [Инструкция для художника](Assets/Game/Art/README.md).

[Как устроены музыкальное ядро и режиссура](Docs/Архитектура.md)
