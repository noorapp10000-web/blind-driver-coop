# usage: dbr.sh msg focus...  : commit on ${BR:-batchA}, push ${BR:-batchA}, make d_<focus> branches from ${BR:-batchA}, dispatch emutest
cd /home/sandbox/blind-driver-coop
msg="$1"; shift
T=$(cat /home/sandbox/.vault/github-token-github-com-8ec375/password)
URL="https://x-access-token:$T@github.com/noorapp10000-web/blind-driver-coop.git"
git add -A; git commit -qm "$msg"; git push -q $URL ${BR:-batchA}:${BR:-batchA} && echo pushed ${BR:-batchA}
for f in "$@"; do b=d_$f; git checkout -q -B $b ${BR:-batchA}; echo -n $f > Assets/Resources/demo_focus.txt; git commit -qam "demo $f"; git push -q -f $URL $b:$b 2>/dev/null; git checkout -q ${BR:-batchA}
 curl -s -X POST -H "Authorization: Bearer $T" -H "Accept: application/vnd.github+json" https://api.github.com/repos/noorapp10000-web/blind-driver-coop/actions/workflows/434792522/dispatches -d "{\"ref\":\"$b\"}" -w "$b %{http_code}\n"; done
