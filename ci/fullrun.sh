#!/bin/bash
adb install -r build/BlindDriver-x86.apk
adb logcat -c
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell monkey -p com.seif.blinddriver -c android.intent.category.LAUNCHER 1
sleep 25
for i in $(seq 1 70); do
  sleep 30
  adb logcat -d -v threadtime > /tmp/logcat.txt
  if [ $((i % 6)) -eq 0 ]; then adb exec-out screencap -p > /tmp/emu_$((i / 6)).png; fi
  if grep -q "ALL DONE" /tmp/logcat.txt; then break; fi
done
adb logcat -d -v threadtime > /tmp/logcat.txt
adb shell dumpsys meminfo com.seif.blinddriver > /tmp/meminfo.txt || true
grep -E 'BD-RUN|FATAL|AndroidRuntime' /tmp/logcat.txt | tail -60 || true
