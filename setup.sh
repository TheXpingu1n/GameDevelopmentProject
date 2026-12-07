#!/usr/bin/env bash
set -e

git lfs install

UNITY_DIR=$(ls -d "$HOME/Unity/Hub/Editor/6000.3."* 2>/dev/null | sort -V | tail -n 1)
if [ -z "$UNITY_DIR" ]; then
    UNITY_DIR=$(ls -d "$HOME/Unity/Hub/Editor/"* 2>/dev/null | sort -V | tail -n 1)
fi

if [ -z "$UNITY_DIR" ]; then
    echo "[ERROR] Unity Editor not found in $HOME/Unity/Hub/Editor/"
    exit 1
fi

git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "\"$UNITY_DIR/Editor/Data/Tools/UnityYAMLMerge\" merge -p \"\$BASE\" \"\$REMOTE\" \"\$LOCAL\" \"\$MERGED\""
git update-index --skip-worktree ProjectSettings/ProjectVersion.txt

echo "[OK] Unity SmartMerge configured with: $UNITY_DIR"
echo "[OK] Git LFS enabled & ProjectVersion.txt locked locally."