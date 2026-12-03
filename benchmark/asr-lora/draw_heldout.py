"""Draw the held-out test set and generate the page where the maintainer corrects it.

Picks takes spread over calendar days (seeded, deterministic), writes under
%LOCALAPPDATA%\\Deckle\\benchmark\\asr-lora: heldout-ids.txt, heldout.jsonl and the
self-contained correction page heldout-correct.html. The written files hold corpus
text and local paths: never print or read them back. This script prints aggregates only.
Standard library only. Reuses corpus loading, WAV duration and loop rule from select_pairs.py.
"""
import argparse
import glob
import json
import os
import pathlib
import random
import sys
from collections import defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import select_pairs as sp  # noqa: E402

DEFAULT_CORPUS = os.path.join(sp.TELE, "corpus")
DEFAULT_AUDIO = os.path.join(sp.TELE, "audio")
MARK = "__HELDOUT_JSON__"


def eligible_takes(corpus, audio, min_take, max_take, since, prefer_raw, exclude):
    out = {}
    for p in glob.glob(os.path.join(corpus, "raw", "*", "corpus.jsonl")):
        for rec in sp.read_jsonl(p):
            pl = rec.get("payload") or {}
            tid, af = pl.get("transcription_id"), pl.get("audio_file")
            if not tid or not af or tid in exclude or tid in out:
                continue
            if prefer_raw and (pl.get("audio_content") or "raw") != "raw":
                continue
            day = str(rec.get("timestamp") or "")[:10]
            if len(day) != 10 or (since and day < since):
                continue
            wav = os.path.join(audio, af)
            if not os.path.isfile(wav):
                continue
            dur = sp.wav_duration(wav)
            if not dur or dur < min_take or dur > max_take:
                continue
            text = pl.get("text") or ""
            if sp.has_loop(sp.norm(text)):
                continue
            d0 = pl.get("duration_seconds") or 0
            if d0 > 0 and max(dur, d0) / min(dur, d0) > 1.2:
                continue
            out[tid] = {"transcription_id": tid, "wav": os.path.abspath(wav),
                        "duration": dur, "day": day, "text": text}
    return out


def draw(takes, minutes, max_per_day, seed):
    rng = random.Random(seed)
    by_day = defaultdict(list)
    for tid in sorted(takes):
        by_day[takes[tid]["day"]].append(tid)
    days = sorted(by_day)
    for d in days:
        rng.shuffle(by_day[d])
    target, cap = minutes * 60.0, max_per_day * 60.0
    total, used, chosen = 0.0, defaultdict(float), []
    active = list(days)
    while active and total < target:
        rng.shuffle(active)
        nxt = []
        for d in active:
            if total >= target:
                nxt.append(d)
                continue
            pick = None
            while by_day[d]:
                tid = by_day[d].pop()
                if used[d] + takes[tid]["duration"] <= cap:
                    pick = tid
                    break
            if pick:
                chosen.append(pick)
                used[d] += takes[pick]["duration"]
                total += takes[pick]["duration"]
            if by_day[d]:
                nxt.append(d)
        active = nxt
    return chosen


def build_html(items):
    data = json.dumps(items, ensure_ascii=False).replace("<", "\\u003c").replace("\u2028", "\\u2028").replace("\u2029", "\\u2029")
    return HTML.replace(MARK, data)


def read_ids(path):
    with open(path, encoding="utf-8") as f:
        return [l.strip() for l in f if l.strip()]


def existing_report(out, audio_unused=None):
    ids = read_ids(os.path.join(out, "heldout-ids.txt"))
    secs, jp = 0.0, os.path.join(out, "heldout.jsonl")
    if os.path.exists(jp):
        secs = sum(r.get("duration", 0) for r in sp.read_jsonl(jp))
    print("heldout set exists, unchanged (use --redraw to replace): %d takes, %.1f minutes" % (len(ids), secs / 60))


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--corpus", default=DEFAULT_CORPUS)
    ap.add_argument("--audio", default=DEFAULT_AUDIO)
    ap.add_argument("--out", default=sp.OUT)
    ap.add_argument("--minutes", type=float, default=18)
    ap.add_argument("--min-take", type=float, default=5)
    ap.add_argument("--max-take", type=float, default=90)
    ap.add_argument("--max-per-day", type=float, default=3, help="minutes")
    ap.add_argument("--seed", type=int, default=20261203)
    ap.add_argument("--since", default=None, help="ISO date YYYY-MM-DD")
    ap.add_argument("--prefer-raw", action=argparse.BooleanOptionalAction, default=True)
    ap.add_argument("--redraw", action="store_true")
    a = ap.parse_args(argv)

    ids_path = os.path.join(a.out, "heldout-ids.txt")
    if os.path.exists(ids_path) and not a.redraw:
        existing_report(a.out)
        return 0

    takes = eligible_takes(a.corpus, a.audio, a.min_take, a.max_take, a.since, a.prefer_raw, set())
    chosen = draw(takes, a.minutes, a.max_per_day, a.seed)
    os.makedirs(a.out, exist_ok=True)
    items = [{"id": t, "audio": pathlib.Path(takes[t]["wav"]).as_uri(), "text": takes[t]["text"]} for t in chosen]
    with open(ids_path, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(t + "\n" for t in chosen)
    with open(os.path.join(a.out, "heldout.jsonl"), "w", encoding="utf-8", newline="\n") as f:
        for t in chosen:
            f.write(json.dumps({"transcription_id": t, "audio_filepath": takes[t]["wav"],
                                "duration": takes[t]["duration"], "text": takes[t]["text"]}, ensure_ascii=False) + "\n")
    with open(os.path.join(a.out, "heldout-correct.html"), "w", encoding="utf-8", newline="\n") as f:
        f.write(build_html(items))

    per = defaultdict(int)
    for t in chosen:
        per[takes[t]["day"]] += 1
    print("eligible takes: %d" % len(takes))
    print("drawn: %d takes, %.1f minutes, %d days" % (len(chosen), sum(takes[t]["duration"] for t in chosen) / 60, len(per)))
    if per:
        print("takes per day: min %d, max %d" % (min(per.values()), max(per.values())))
    return 0


HTML = r"""<!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Deckle – correction du jeu de test</title>
<style>
:root{color-scheme:light dark;--bg:#fafafa;--fg:#1b1b1b;--mut:#666;--card:#fff;--bd:#c8c8c8;--acc:#1a5fb4}
@media (prefers-color-scheme:dark){:root{--bg:#161616;--fg:#e8e8e8;--mut:#9a9a9a;--card:#222;--bd:#444;--acc:#7ab3ff}}
body{margin:0;background:var(--bg);color:var(--fg);font:18px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}
main{max-width:920px;margin:0 auto;padding:16px}
header{display:flex;gap:16px;align-items:baseline;flex-wrap:wrap;justify-content:space-between}
#count{font-size:24px;font-weight:600}#mins,#st{color:var(--mut)}
audio{width:100%;margin:12px 0}
textarea{width:100%;box-sizing:border-box;min-height:260px;font:inherit;font-size:24px;line-height:1.5;padding:12px;background:var(--card);color:var(--fg);border:2px solid var(--bd);border-radius:8px;resize:vertical}
textarea:focus{outline:none;border-color:var(--acc)}
.row{display:flex;gap:8px;flex-wrap:wrap;margin:12px 0}
button,label.btn{font:inherit;padding:6px 14px;background:var(--card);color:var(--fg);border:1px solid var(--bd);border-radius:6px;cursor:pointer}
#help{position:sticky;bottom:0;background:var(--bg);border-top:1px solid var(--bd);padding:8px 16px;font-size:14px;color:var(--mut);text-align:center}
.tag{font-weight:600}.ok{color:#2a8a3a}.un{color:#c0392b}
</style></head><body>
<main>
<header><span id="count"></span><span id="mins"></span><span id="st"></span></header>
<audio id="au" controls preload="auto"></audio>
<textarea id="tx" spellcheck="false" aria-label="Texte"></textarea>
<div class="row">
<button id="bPrev">← Précédent</button><button id="bOk">Valider ↵</button><button id="bBad">Inutilisable</button>
<button id="bSave">Enregistrer</button>
<label class="btn">Reprendre un fichier<input id="fi" type="file" accept=".jsonl,.json,.txt" hidden></label>
</div>
<div id="end" hidden><p><b>Terminé.</b> Enregistre heldout-ref.jsonl dans le dossier de sortie.</p></div>
</main>
<div id="help">Ctrl+Entrée valider · Ctrl+Espace / Échap lecture-pause · Ctrl+← rejouer 3 s · Ctrl+Retour arrière précédent · Ctrl+Maj+X inutilisable · Ctrl+S enregistrer</div>
<script type="application/json" id="heldout-data">__HELDOUT_JSON__</script>
<script>
(function(){
"use strict";
var items=JSON.parse(document.getElementById("heldout-data").textContent);
var KEY="deckle-heldout:"+(items.length?items[0].id:"vide");
var au=document.getElementById("au"),tx=document.getElementById("tx");
var done={},idx=0;
function lsGet(){try{return localStorage.getItem(KEY)}catch(e){return null}}
function lsSet(v){try{localStorage.setItem(KEY,v)}catch(e){}}
function persist(){lsSet(JSON.stringify({i:idx,done:done}))}
(function load(){var s=lsGet();if(!s)return;try{var o=JSON.parse(s);if(o&&o.done)done=o.done;if(typeof o.i==="number")idx=Math.min(Math.max(0,o.i),items.length)}catch(e){}})();
function nDone(){return Object.keys(done).length}
function dur(){var s=0;for(var k in done){s+=(done[k].d||0)}return s}
function $(i){return document.getElementById(i)}
function play(){var p=au.play();if(p&&p.catch)p.catch(function(){})}
function show(auto){
 var fin=idx>=items.length;
 $("end").hidden=!fin;
 if(fin){au.pause();tx.value="";tx.disabled=true;$("count").textContent=items.length+" / "+items.length;status();return}
 tx.disabled=false;
 var it=items[idx],d=done[it.id];
 $("count").textContent=(idx+1)+" / "+items.length;
 au.src=it.audio;
 tx.value=d&&d.status==="ok"?d.ref:(d?it.text:it.text);
 status();
 tx.focus();
 if(auto)play();
}
function status(){
 var it=items[idx],d=it&&done[it.id];
 $("mins").textContent=Math.round(dur()/6)/10+" min faites ("+nDone()+" prises)";
 $("st").innerHTML=d?(d.status==="ok"?'<span class="tag ok">validée</span>':'<span class="tag un">inutilisable</span>'):"";
}
function commit(status){
 var it=items[idx];if(!it)return;
 var ref=tx.value.replace(/\s+/g," ").trim();
 done[it.id]={ref:status==="ok"?ref:it.text.replace(/\s+/g," ").trim(),status:status,edited:status==="ok"&&ref!==it.text.replace(/\s+/g," ").trim(),d:(isFinite(au.duration)?au.duration:0)};
 idx++;persist();show(true);
}
function back(){if(idx>0){idx--;persist();show(true)}}
function pp(){if(au.paused)play();else au.pause()}
function replay(){au.currentTime=Math.max(0,au.currentTime-3);play()}
function save(){
 var lines=[];
 items.forEach(function(it){var d=done[it.id];if(d)lines.push(JSON.stringify({transcription_id:it.id,ref:d.ref,status:d.status,edited:!!d.edited}))});
 var b=new Blob([lines.join("\n")+(lines.length?"\n":"")],{type:"application/x-ndjson"});
 var a=document.createElement("a");a.href=URL.createObjectURL(b);a.download="heldout-ref.jsonl";
 document.body.appendChild(a);a.click();setTimeout(function(){URL.revokeObjectURL(a.href);a.remove()},1000);
}
function resume(text){
 var known={};items.forEach(function(it,i){known[it.id]=i});var n=0,first=items.length;
 text.split("\n").forEach(function(l){
  l=l.trim();if(!l)return;
  try{var o=JSON.parse(l);if(o.transcription_id in known){done[o.transcription_id]={ref:o.ref||"",status:o.status==="unusable"?"unusable":"ok",edited:!!o.edited,d:0};n++}}catch(e){}
 });
 idx=items.length;for(var i=0;i<items.length;i++){if(!done[items[i].id]){idx=i;break}}
 persist();show(false);
}
function readFile(f){if(!f)return;var r=new FileReader();r.onload=function(){resume(String(r.result))};r.readAsText(f)}
$("fi").addEventListener("change",function(e){readFile(e.target.files[0])});
document.addEventListener("dragover",function(e){e.preventDefault()});
document.addEventListener("drop",function(e){e.preventDefault();if(e.dataTransfer.files.length)readFile(e.dataTransfer.files[0])});
$("bPrev").onclick=back;$("bOk").onclick=function(){commit("ok")};$("bBad").onclick=function(){commit("unusable")};$("bSave").onclick=save;
document.addEventListener("keydown",function(e){
 var c=e.ctrlKey||e.metaKey,k=e.key;
 if(c&&k==="Enter"){e.preventDefault();commit("ok")}
 else if((c&&k===" ")||k==="Escape"){e.preventDefault();pp()}
 else if(c&&k==="ArrowLeft"&&!e.shiftKey){e.preventDefault();replay()}
 else if(c&&k==="Backspace"){e.preventDefault();back()}
 else if(c&&e.shiftKey&&(k==="X"||k==="x")){e.preventDefault();commit("unusable")}
 else if(c&&(k==="s"||k==="S")){e.preventDefault();save()}
});
show(true);
})();
</script></body></html>
"""

if __name__ == "__main__":
    sys.exit(main())
