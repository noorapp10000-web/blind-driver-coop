# usage: disp.sh msg focus1 focus2 ...
cd /home/sandbox/blind-driver-coop
msg="$1"; shift
git add -A; git commit -qm "$msg"
URL="https://x-access-token:$(cat /home/sandbox/.vault/github-token-github-com-8ec375/password)@github.com/noorapp10000-web/blind-driver-coop.git"
git push -q $URL main:main && echo pushed main
T=$(cat /home/sandbox/.vault/github-token-github-com-8ec375/password)
for f in "$@"; do b=d_$f; git checkout -q -B $b main; echo -n $f > Assets/Resources/demo_focus.txt; git commit -qam "demo $f"; git push -q -f $URL $b:$b 2>/dev/null; git checkout -q main
 curl -s -X POST -H "Authorization: Bearer $T" -H "Accept: application/vnd.github+json" https://api.github.com/repos/noorapp10000-web/blind-driver-coop/actions/workflows/434792522/dispatches -d "{\"ref\":\"$b\"}" -w "$b %{http_code}\n"; done
