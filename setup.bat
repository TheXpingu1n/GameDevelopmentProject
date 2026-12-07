@echo off
git lfs install

set "UNITY_DIR="
for /d %%i in ("C:\Program Files\Unity\Hub\Editor\6000.3.*") do set "UNITY_DIR=%%i"
if "%UNITY_DIR%"=="" (
    for /d %%i in ("C:\Program Files\Unity\Hub\Editor\*") do set "UNITY_DIR=%%i"
)

if "%UNITY_DIR%"=="" (
    echo [ERROR] Unity Editor not found in C:\Program Files\Unity\Hub\Editor\
    pause
    exit /b 1
)

set "UNITY_SLASH=%UNITY_DIR:\=/%"
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "\"%UNITY_SLASH%/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p \"$BASE\" \"$REMOTE\" \"$LOCAL\" \"$MERGED\""
git update-index --skip-worktree ProjectSettings/ProjectVersion.txt

echo [OK] Unity SmartMerge configured with: %UNITY_DIR%
echo [OK] Git LFS enabled and ProjectVersion.txt locked locally.
pause