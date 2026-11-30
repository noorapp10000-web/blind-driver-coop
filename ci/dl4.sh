# usage: dl4.sh outname runid ; montage in NUMERIC order with labels
T=$(cat /home/sandbox/.vault/github-token-github-com-8ec375/password); R=noorapp10000-web/blind-driver-coop
d=$1; id=$2; mkdir -p /downloads/$d; cd /downloads/$d; U=$(curl -s -H "Authorization: Bearer $T" https://api.github.com/repos/$R/actions/runs/$id/artifacts | jq -r '.artifacts[0].archive_download_url'); curl -sL -H "Authorization: Bearer $T" "$U" -o a.zip && unzip -qo a.zip
L=$(for i in $(seq 1 16); do [ -f emu_$i.png ] && echo "-label $i emu_$i.png"; done)
montage $L -tile 4x4 -geometry 480x270+2+2 -pointsize 28 -fill red mont.png
echo $d fatal=$(grep -c FATAL logcat.txt)
