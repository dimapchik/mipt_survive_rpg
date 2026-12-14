# Windows-сборка 0.4.0

## Игроку

Скачайте [комплект сдачи 0.4.0](https://github.com/dimapchik/mipt_survive_rpg/releases/download/v0.4.0/mipt-survive-rpg-submission-0.4.0.zip). Распакуйте весь архив, откройте папку игры и запустите **MIPTSurviveRPG.exe**. Unity и браузер не требуются; подключение к сети не используется. Не отделяйте EXE от Data, MonoBleedingEdge и DLL. Файлы «Source code» на GitHub предназначены для разработки.

Материалы защиты находятся в output/pdf/, короткий сценарий описан в [памятке](submission.md). Комплект содержит новый player 0.4.0 со встроенным демо и обновлённым балансом.

WASD/стрелки или клик по земле — идти; E — взаимодействие; M — карта локаций; N — расписание; J — дисциплины; K — навыки; I — рюкзак; F5/F9 — сохранить/загрузить; Esc — закрыть панель. Все панели и действия доступны также кнопками.

Для сдачи выберите «Короткое демо» в главном меню и следуйте подсказкам справа. Оно использует отдельный demo-v3.json; вручную копировать JSON не требуется.

Полная игра: семь дней, три зачёта. Начните с расписания и первой пары матанализа в понедельник в 09:00. Допуск по каждому предмету: два посещения и два ДЗ. На ответ у профессора нужен час в день дедлайна. Подробные правила есть в игре.

Сохранение находится в %USERPROFILE%/AppData/LocalLow/dimapchik/MIPT Survive RPG/week-v3.json. Предыдущая запись — week-v3.json.bak. Если v3 отсутствует, загрузка автоматически переносит week-v2.json от 0.2; старый файл сохраняется. Для отдельного тестового профиля можно запустить EXE с --save-directory PATH. Игра проверяет данные; резервную копию при необходимости можно вручную скопировать на место основного файла при закрытой игре.

## Разработчику

1. Установите Unity 6000.7.0f1 и Windows Build Support (Mono). Для первого импорта нужны сеть и Git: версии MCP-пакетов зафиксированы в manifest/packages-lock.
2. Откройте папку Unity как проект. Дождитесь импорта и компиляции.
3. Меню MIPT → Create or open weekly campus. Оно сохраняет сцену и ссылку на материал URP, необходимую конечной сборке.
4. MIPT → Run model checks: должно быть passed 30, failed 0. MIPT → Export submission checks обновляет docs/native-model-checks.json и демонстрационный fixture из обычных команд модели.
5. MIPT → Build Windows prototype. По умолчанию результат в builds/windows рядом с Unity-проектом. Переменная MIPT_BUILD_DIR позволяет выбрать другой диск.
6. Упакуйте из корня репозитория:

```powershell
./scripts/package-windows.ps1 -BuildPath ./builds/windows
```

Скрипт копирует только файлы player, добавляет инструкции, документы, PDF и демонстрационный сейв, создаёт ZIP и SHA-256. По умолчанию архив в builds/. Можно задать -OutputPath для другого каталога. Кэш Library, логи, отладочные резервные каталоги Unity и пользовательские сейвы в пакет не входят. Сейв в docs/demo/ создан специально для показа обычными игровыми командами.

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

## Обновление PDF

Тексты плана хранятся в docs/production-pipeline.md, листа защиты — в docs/defense-brief.html. Генератор scripts/build-submission-pdfs.py создаёт PDF в output/pdf/; нужны Python 3, reportlab и шрифты Arial (на Windows доступны в системной папке Fonts). Версию и адреса закреплённого релиза генератор берёт из Content.Version. После изменения текста повторите генерацию и визуально проверьте все страницы. Промежуточные изображения не входят в Git.

Проверка всех экранов: `MIPTSurviveRPG.exe --tour-check --tour-output PATH`. Запускается в видимом графическом окне, сохраняет снимки локаций и состояний UI и отчёт tour-checks.txt; пользовательский сейв не записывается. Проверка не заменяет независимый плейтест.
