# Windows-сборка 0.2.0

## Игроку

Скачайте ZIP в [релизе v0.2.0](https://github.com/dimapchik/mipt_survive_rpg/releases/tag/v0.2.0). Распакуйте весь архив, откройте папку игры и запустите **MIPTSurviveRPG.exe**. Unity и браузер не требуются; подключение к сети не используется. Не отделяйте EXE от Data, MonoBleedingEdge и DLL.

WASD/стрелки или клик по земле — идти; E — взаимодействие; N — расписание; J — дисциплины; K — навыки; I — рюкзак; F5/F9 — сохранить/загрузить; Esc — закрыть панель. Все панели и действия доступны также кнопками.

Семь дней, три зачёта. Начните с расписания и первой пары матанализа в понедельник в 09:00. Допуск по каждому предмету: два посещения и два ДЗ. На ответ у профессора нужен час в день дедлайна. Подробные правила есть в игре.

Сохранение находится в %USERPROFILE%/AppData/LocalLow/dimapchik/MIPT Survive RPG/week-v2.json. Предыдущая запись — week-v2.json.bak. Игра проверяет данные; резервную копию при необходимости можно вручную скопировать на место основного файла при закрытой игре.

## Разработчику

1. Установите Unity 6000.7.0f1 и Windows Build Support (Mono). Для первого импорта нужны сеть и Git: версии MCP-пакетов зафиксированы в manifest/packages-lock.
2. Откройте папку Unity как проект. Дождитесь импорта и компиляции.
3. Меню MIPT → Create or open weekly campus. Оно сохраняет сцену и ссылку на материал URP, необходимую конечной сборке.
4. MIPT → Run model checks: должно быть passed 18, failed 0.
5. MIPT → Build Windows prototype. По умолчанию результат в builds/windows рядом с Unity-проектом. Переменная MIPT_BUILD_DIR позволяет выбрать другой диск.
6. Упакуйте из корня репозитория:

```powershell
./scripts/package-windows.ps1 -BuildPath ./builds/windows
```

Скрипт копирует только файлы player, добавляет инструкции и документы, создаёт ZIP и SHA-256. По умолчанию архив в builds/. Можно задать -OutputPath для другого каталога. Кэш Library, логи, отладочные резервные каталоги Unity и пользовательские сейвы в пакет не входят.

Для batch-сборки из закрытого проекта:

```powershell
& 'PATH/Unity.exe' -batchmode -quit -projectPath './Unity' -executeMethod MiptBuild.BuildWindows -logFile './unity-build.log'
```

Здесь PATH заменяется реальным путём к установленному Editor. Не запускайте второй процесс сборки для проекта, уже открытого в Editor.

## Проверка готового пакета

Распакуйте ZIP в новую папку. Выполните команды ниже и дождитесь завершения процесса; обе должны вернуть exit code 0:

```powershell
$check = Start-Process ./MIPTSurviveRPG.exe -ArgumentList '-batchmode -nographics --self-test --test-output model-checks.json' -PassThru -Wait
$check.ExitCode
$scene = Start-Process ./MIPTSurviveRPG.exe -ArgumentList '--scene-check --scene-output scene-check.png' -PassThru -Wait
$scene.ExitCode
```

Вторую проверку запускайте с видимым окном: скрытый/minimized player может не рисовать GUI. Проверьте снимок, затем запустите обычную игру и пройдите короткий сценарий из QA. Требуется графический сеанс Windows, не headless runner.

Library не хранится в Git. На машине разработки кэш перенесён на D через локальную junction из-за нехватки места на C; это настройка рабочего окружения, для другого checkout она не нужна. Не копируйте Library вместе с исходниками.

Браузерные scripts/build.cjs и package.ps1 оставлены для старой версии 0.1, Windows-билд они не создают.
