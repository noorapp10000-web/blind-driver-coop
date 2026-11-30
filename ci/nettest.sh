#!/bin/bash
pip install websockets -q 2>&1 | tail -1
adb install -r build/BlindDriver-x86.apk
adb logcat -c
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell monkey -p com.seif.blinddriver -c android.intent.category.LAUNCHER 1
CODE=""
for i in $(seq 1 40); do
  sleep 3
  CODE=$(adb logcat -d -s Unity | grep -o 'ROOMCODE=[0-9]*' | tail -1 | cut -d= -f2)
  [ -n "$CODE" ] && break
done
echo "room code: $CODE"
adb exec-out screencap -p > /tmp/emu_0.png
python3 ci/bot.py "$CODE" > /tmp/bot.log 2>&1 &
BOT=$!
for i in $(seq 1 45); do
  sleep 5
  adb exec-out screencap -p > /tmp/emu_$i.png
  kill -0 $BOT 2>/dev/null || break
done
sleep 2
adb logcat -d -v threadtime > /tmp/logcat.txt
grep -E "BD-NET|FATAL|AndroidRuntime" /tmp/logcat.txt | grep -v "status role" | head -80
echo ---- BOT
cat /tmp/bot.log
