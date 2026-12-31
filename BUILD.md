# Portable build / Сборка Portable

Windows x64, PowerShell 7.4+, .NET SDK 10.0.405. Use an empty target directory that does not yet exist. Use the same SDK and verified NuGet runtime packs pinned in dependencies.json. Run from the extracted source tree.

    ./Build-Portable.ps1 ../portable-output

Выполняйте из распакованного архива исходников. Выберите новое имя каталога. Скрипт проверяет контрольные суммы и подписи пакетов среды. Сборка не требует архива Flowseal. Файл engine/ciadpi.exe уже включён в архив исходников. Его проверяют по SHA-256 до копирования. Скрипт Build-ByeDPI.ps1 описывает отдельную сборку из указанной в dependencies.json ревизии с помощью Zig.

This source distribution includes the verified native ByeDPI executable. For a separate native rebuild, see Build-ByeDPI.ps1 and dependencies.json. The external Flowseal archive is not required for compilation. This edition embeds no online update key. No installer is built.
