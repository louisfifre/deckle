"""Build the "unsure places" review page for the maintainer's dictations.

Takes Parakeet's words (with their probabilities), aligns them with the stored label
(Whisper), marks the places where the model is unsure or where the two models differ,
and writes one self-contained HTML page (keyboard only, audio from the original WAVs).

PRIVACY: dictations are personal data. This script prints figures only, never text.
Standard library only.
"""
import argparse
import json
import os
import re
import sys
from urllib.parse import quote

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from select_pairs import norm, parakeet_words, whisper_words, align, read_jsonl  # noqa: E402

LOCAL = os.environ.get("LOCALAPPDATA", "")
DATA = os.path.join(LOCAL, "Deckle", "benchmark", "asr-lora")
SP = "\u2581"


def prep_tokens(tokens):
    """Attach punctuation-only words to the previous word so their text is kept."""
    groups = []
    for t in tokens:
        p = t.get("piece", "")
        if p.startswith(" "):  # the pass files store the word mark as a plain space
            p = SP + p.lstrip(" ")
            t = dict(t, piece=p)
        if p.startswith(SP) or not groups:
            groups.append([t])
        else:
            groups[-1].append(t)
    out = []
    for gi, g in enumerate(groups):
        text = "".join(t.get("piece", "") for t in g).replace(SP, "")
        if gi > 0 and not norm(text):
            first = dict(g[0])
            first["piece"] = first.get("piece", "").replace(SP, "")
            g = [first] + g[1:]
        out.extend(g)
    return out


def analyze(wtext, rec, low_prob=0.6, merge_gap=1.0, margin=0.4):
    """-> dict(words=[{text,start,end,prob}], places=[...]) for one take."""
    audio_s = float(rec.get("audio_s") or 0.0)
    pw = parakeet_words(prep_tokens(rec.get("tokens") or []), audio_s)
    words = [{"text": w["text"], "start": w["start"], "end": w["end"], "prob": w["prob"]} for w in pw]
    if not pw:
        return {"words": words, "places": []}
    groups, ww = whisper_words(wtext)
    ptok, pw_of = [], []
    for k, w in enumerate(pw):
        for x in w["norm"].split():
            ptok.append(x)
            pw_of.append(k)
    ops = align([w for w, _ in ww], ptok)
    diff = set()
    anchor = {}  # whisper token index -> parakeet word index
    last = None
    for op, i, j in ops:
        if op in ("M", "S", "I"):
            last = pw_of[j]
            if op != "M":
                diff.add(last)
            if i is not None:
                anchor[i] = last
        else:  # D: whisper word Parakeet lacks
            a = last if last is not None else 0
            anchor[i] = a
            diff.add(a)
    low = {k for k, w in enumerate(pw) if w["prob"] < low_prob}
    flagged = sorted(diff | low)
    spans = []
    for k in flagged:
        if spans and words[k]["start"] - words[spans[-1][1]]["end"] < merge_gap:
            spans[-1][1] = k
            spans[-1][2] = spans[-1][2] or k in diff
        else:
            spans.append([k, k, k in diff])
    places = []
    for lo, hi, differs in spans:
        ptext = " ".join(w["text"] for w in words[lo:hi + 1])
        idx = sorted(i for i, a in anchor.items() if lo <= a <= hi)
        gi = []
        for i in idx:
            if ww[i][1] not in gi:
                gi.append(ww[i][1])
        other = " ".join(groups[g] for g in gi)
        if norm(other) == norm(ptext):
            other = None
        ws = words[lo]["start"]
        places.append({
            "lo": lo, "hi": hi, "text": ptext, "other": other, "differs": bool(differs),
            "ts": ws,
            "ws": max(0.0, ws - margin),
            "we": min(audio_s, words[hi]["end"] + margin),
            "minp": min(w["prob"] for w in words[lo:hi + 1]),
        })
    return {"words": words, "places": places}


def file_url(path):
    p = os.path.abspath(path).replace("\\", "/")
    return "file:///" + quote(p, safe="/:")


def load_takes(a):
    """-> list of takes (dicts with id, audio, audio_s, words, places)."""
    if a.set == "heldout":
        base = [(r["transcription_id"], r.get("audio_filepath", ""), r.get("text", ""))
                for r in read_jsonl(os.path.join(a.data, "heldout.jsonl"))]
        passes = os.path.join(a.data, "pass", "heldout-pass.jsonl")
    else:
        base = [(r["transcription_id"], r.get("wav", ""), r.get("text", ""))
                for r in read_jsonl(os.path.join(a.data, "candidates.jsonl"))]
        passes = os.path.join(a.data, "model-pass.jsonl")
    pm = {}
    if os.path.exists(passes):
        for r in read_jsonl(passes):
            pm[r.get("transcription_id")] = r
    takes = []
    for tid, wav, text in base:
        r = pm.get(tid)
        if not r or r.get("error"):
            continue
        res = analyze(text, r, a.low_prob, a.merge_gap, a.margin)
        res.update({"id": tid, "audio": file_url(wav) if wav else "", "audio_s": float(r.get("audio_s") or 0.0)})
        takes.append(res)
    return takes


def figures(takes):
    nw = sum(len(t["words"]) for t in takes)
    pl = [p for t in takes for p in t["places"]]
    inside = sum(p["hi"] - p["lo"] + 1 for p in pl)
    secs = sum(p["we"] - p["ws"] for p in pl)
    diff = sum(1 for p in pl if p["differs"])
    return {
        "takes": len(takes), "words": nw, "places": len(pl),
        "share_words_in_places": inside / nw if nw else 0.0,
        "listening_min": secs / 60.0,
        "places_models_differ": diff, "places_low_only": len(pl) - diff,
    }


def print_figures(f):
    print("takes: %d" % f["takes"])
    print("words: %d" % f["words"])
    print("unsure places: %d" % f["places"])
    print("share of words inside places: %.1f%%" % (100 * f["share_words_in_places"]))
    print("total listening time: %.1f min" % f["listening_min"])
    print("places where the two models differ: %d; places only low confidence: %d" % (
        f["places_models_differ"], f["places_low_only"]))


HTML = r"""<!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Endroits à vérifier</title>
<style>
:root{--bg:#fafaf7;--fg:#1d1d1b;--mute:#666;--card:#fff;--line:#d8d6cc;--warn:#ffe38a;--cur:#ffb84d;--ok:#bfe5c0;--oth:#bcd7f5;--fix:#e5c8f0;--acc:#1b6ac9}
@media (prefers-color-scheme:dark){:root{--bg:#161616;--fg:#eee;--mute:#a0a0a0;--card:#222;--line:#444;--warn:#6b5a12;--cur:#a8650c;--ok:#235a27;--oth:#1f4a7a;--fix:#5b2d6e;--acc:#7db3f5}}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--fg);font-family:system-ui,-apple-system,"Segoe UI",sans-serif;line-height:1.5}
main{max-width:58rem;margin:0 auto;padding:1rem}
.top{display:flex;flex-wrap:wrap;gap:.4rem 1.5rem;font-size:1rem;color:var(--mute);border-bottom:1px solid var(--line);padding-bottom:.6rem}
.top b{color:var(--fg)}
.bar{height:.4rem;background:var(--line);border-radius:.2rem;margin:.5rem 0 1rem}
.bar i{display:block;height:100%;background:var(--acc);border-radius:.2rem}
#text{background:var(--card);border:1px solid var(--line);border-radius:.6rem;padding:1.2rem 1.4rem;font-size:clamp(1.35rem,2.6vw,1.9rem);line-height:1.8}
.p{background:var(--warn);border-radius:.3rem;padding:.05em .2em}
.p.ok{background:var(--ok)}.p.other{background:var(--oth)}.p.fix{background:var(--fix)}
.p.cur{background:var(--cur);outline:3px solid var(--acc);outline-offset:1px;font-weight:700;text-decoration:underline;text-underline-offset:.15em}
.hint{display:block;font-size:1rem;font-weight:400;text-decoration:none;color:var(--fg)}
#legend{margin:0 0 .6rem;font-size:1rem;color:var(--mute)}
#text input{font:inherit;width:min(30rem,90%);padding:.1em .3em;color:var(--fg);background:var(--card);border:2px solid var(--acc);border-radius:.3rem}
#other{margin:.8rem 0 0;font-size:1rem;color:var(--mute);min-height:1.5rem}
#other b{color:var(--fg)}
#msg{margin:1rem 0;font-size:1.2rem}
.row{display:flex;flex-wrap:wrap;gap:.6rem;margin:1rem 0}
button{font:inherit;padding:.4rem .9rem;border:1px solid var(--line);border-radius:.4rem;background:var(--card);color:var(--fg);cursor:pointer}
#help{margin-top:1.5rem;padding-top:.8rem;border-top:1px solid var(--line);font-size:1rem;color:var(--fg)}
#help ul{list-style:none;margin:0;padding:0}#help li{margin:.2rem 0}
kbd{font:inherit;font-weight:600;border:1px solid var(--line);border-radius:.25rem;padding:0 .35rem;background:var(--card);color:var(--fg)}
@media (max-width:640px){main{padding:.6rem}#text{padding:.8rem}}
</style></head><body><main>
<div class="top"><span id="tk"></span><span id="pl"></span><span id="pr"></span></div>
<div class="bar"><i id="barfill" style="width:0"></i></div>
<div id="legend">En jaune : les endroits à vérifier. Souligné : celui en cours. Vert, bleu ou violet : vérifié.</div>
<div id="text"></div>
<div id="other"></div>
<div id="msg"></div>
<div class="row"><button type="button" id="save" tabindex="-1">Enregistrer (Ctrl+S)</button><button type="button" id="load" tabindex="-1">Ouvrir mon travail enregistré</button><input type="file" id="file" accept=".jsonl,.json,.txt" hidden><span id="note" style="align-self:center;color:var(--mute)"></span></div>
<div id="help"><ul><li><kbd>Espace</kbd> : écouter</li><li><kbd>Entrée</kbd> : c’est juste, suivant</li><li><kbd>E</kbd> : corriger</li><li><kbd>2</kbd> : autre proposition</li><li><kbd>Retour arrière</kbd> : revenir au choix d’avant</li><li><kbd>L</kbd> : écouter toute la prise</li><li><kbd>U</kbd> : prise inutilisable</li><li><kbd>Ctrl+S</kbd> : enregistrer</li></ul></div>
<script type="application/json" id="data">__DATA__</script>
<script>
(function(){
var D=JSON.parse(document.getElementById('data').textContent),T=D.takes,N=T.length;
var KEY='deckle-unsure:'+(N?T[0].id:'');
var S={t:0,p:0,dirty:false,dec:T.map(function(t){return t.places.map(function(){return null})}),
 fx:T.map(function(t){return t.places.map(function(){return ''})}),st:T.map(function(t){return t.places.length?null:'ok'})};
var fixing=false,au=null,auT=-1,mode='',timer=null,started=false;
function $(i){return document.getElementById(i)}
function seekP(){S.p=0;if(S.t<N){var Q=T[S.t].places;for(var q=0;q<Q.length;q++){S.p=q;if(S.dec[S.t][q]===null)break}}}
function seek(){S.t=N;for(var t=0;t<N;t++){if(S.st[t]===null){S.t=t;break}}seekP()}
function persist(){try{localStorage.setItem(KEY,JSON.stringify({dirty:S.dirty,k:T.map(function(t,i){
 return {id:t.id,n:t.places.length,dec:S.dec[i],fx:S.fx[i],st:S.st[i]}})}))}catch(e){}}
function restore(){try{var s=localStorage.getItem(KEY);if(!s)return;var o=JSON.parse(s),m={};
 (o.k||[]).forEach(function(k){m[k.id]=k});
 for(var t=0;t<N;t++){var k=m[T[t].id],n=T[t].places.length;
  if(!k||k.n!==n||!k.dec||k.dec.length!==n||!k.fx||k.fx.length!==n)continue;
  S.dec[t]=k.dec;S.fx[t]=k.fx;S.st[t]=n?(k.st===undefined?null:k.st):'ok'}
 S.dirty=!!o.dirty;seek()}catch(e){}}
function ptext(t,p){var d=S.dec[t][p],pl=T[t].places[p];
 if(d==='other')return pl.other;if(d==='fix')return S.fx[t][p];return pl.text}
function refOf(t){var W=T[t].words,P=T[t].places,out=[],i=0,k=0;
 while(i<W.length){if(k<P.length&&P[k].lo===i){var x=ptext(t,k);if(x!=='')out.push(x);i=P[k].hi+1;k++}
  else{out.push(W[i].text);i++}}
 return out.join(' ')}
function warn(s){$('msg').textContent=s}
function stopAudio(){if(timer){clearInterval(timer);timer=null}if(au){try{au.pause()}catch(e){}}mode=''}
function getAudio(){if(auT!==S.t){stopAudio();au=null;auT=S.t;
  if(S.t<N&&T[S.t].audio){var a=new Audio(T[S.t].audio);a.preload='auto';au=a;
   a.addEventListener('error',function(){if(au===a){stopAudio();warn('Son introuvable pour cette prise.')}})}}return au}
function playFrom(s,e,m){var a=getAudio();if(!a){warn('Son introuvable pour cette prise.');return}stopAudio();mode=m;
 if(a.error){stopAudio();warn('Son introuvable pour cette prise.');return}
 function go(){try{a.currentTime=s}catch(x){}var pr=a.play();if(pr&&pr.catch)pr.catch(function(){});
  timer=setInterval(function(){if(a.ended||a.currentTime>=e){stopAudio()}},25)}
 if(a.readyState>=1)go();else a.addEventListener('loadedmetadata',go,{once:true})}
function playPlace(){var t=S.t;if(t>=N)return;var P=T[t].places;if(S.p<P.length)playFrom(P[S.p].ws,P[S.p].we,'window')}
function playWhole(){var t=S.t;if(t>=N)return;var P=T[t].places,ts=0;
 if(P.length)ts=P[Math.min(S.p,P.length-1)].ts;playFrom(Math.max(0,ts-2),1e9,'whole')}
function stats(){var done=0,all=0,left=0;
 for(var t=0;t<N;t++){for(var p=0;p<T[t].places.length;p++){all++;
  if(S.dec[t][p]!==null||S.st[t]==='unusable')done++;else left+=T[t].places[p].we-T[t].places[p].ws}}
 return {done:done,all:all,left:left}}
function hasProgress(){for(var t=0;t<N;t++){if(!T[t].places.length)continue;if(S.st[t]!==null)return true;
 for(var p=0;p<S.dec[t].length;p++)if(S.dec[t][p]!==null)return true}return false}
function render(){
 var st=stats(),sec=Math.round(st.left);
 $('barfill').style.width=(st.all?100*st.done/st.all:100)+'%';
 $('pr').innerHTML='Vérifié : <b>'+st.done+' sur '+st.all+'</b> · '+(st.left<60?'Reste environ <b>'+sec+' s</b> d\u2019écoute':'Reste environ <b>'+Math.round(st.left/60)+' min</b> d\u2019écoute');
 var tx=$('text'),ot=$('other'),mg=$('msg');tx.textContent='';ot.textContent='';mg.textContent='';
 if(S.t>=N){$('tk').innerHTML='<b>Terminé</b>';$('pl').textContent='';
  mg.textContent='Toutes les prises sont vues. Appuyez sur Ctrl+S pour enregistrer le fichier.';return}
 var t=S.t,P=T[t].places,W=T[t].words,n=P.length,curEl=null;
 $('tk').innerHTML='Prise <b>'+(t+1)+' / '+N+'</b>';
 $('pl').innerHTML='Endroit <b>'+(S.p+1)+' / '+n+'</b> dans cette prise';
 var i=0,k=0;
 while(i<W.length){
  if(k<n&&P[k].lo===i){var sp=document.createElement('span'),d=S.dec[t][k];
   sp.className='p'+(d==='ok'?' ok':d==='other'?' other':d==='fix'?' fix':'')+(k===S.p?' cur':'');
   if(k===S.p)curEl=sp;
   if(k===S.p&&fixing){var inp=document.createElement('input');inp.type='text';inp.value=S.fx[t][k]!==''?S.fx[t][k]:P[k].text;inp.id='fixin';
    inp.setAttribute('aria-label','Texte corrigé');sp.appendChild(inp);
    var h=document.createElement('span');h.className='hint';h.textContent='Entrée : garder · Échap : annuler';sp.appendChild(h)}
   else sp.textContent=ptext(t,k);
   tx.appendChild(sp);tx.appendChild(document.createTextNode(' '));i=P[k].hi+1;k++}
  else{tx.appendChild(document.createTextNode(W[i].text+' '));i++}}
 if(!W.length)tx.textContent='(rien de reconnu)';
 if(S.p<n&&P[S.p].other!==null){var o=P[S.p].other;ot.innerHTML='Autre proposition : <b></b> <span>· touche 2 pour la prendre</span>';
  ot.querySelector('b').textContent=o===''?'(rien à cet endroit)':o}
 if(fixing)mg.textContent='Écrivez la correction. Entrée pour garder, Échap pour annuler.';
 else if(!started&&st.done===0)mg.textContent='Appuyez sur Espace pour écouter.';
 else mg.textContent='Écoutez l\u2019endroit marqué (Espace). Entrée si le texte est juste.';
 if(fixing){var f=$('fixin');if(f){f.focus();f.select()}}
 if(curEl){try{curEl.scrollIntoView({block:'center'})}catch(e){}}
}
function advance(){var t=S.t;if(S.p+1>=T[t].places.length)finish('ok');
 else{S.p++;S.dirty=true;persist();render();playPlace()}}
function decide(c){if(S.t>=N)return;
 if(c==='other'&&T[S.t].places[S.p].other===null)return;
 S.dec[S.t][S.p]=c;advance()}
function finish(s){if(S.t>=N)return;S.st[S.t]=s;S.t++;while(S.t<N&&S.st[S.t]!==null)S.t++;
 seekP();fixing=false;stopAudio();S.dirty=true;persist();render();
 if(S.t<N)playPlace()}
function back(){fixing=false;stopAudio();
 if(S.t<N&&S.p>0){S.p--;S.dec[S.t][S.p]=null}
 else{var t=S.t>=N?N-1:S.t-1;while(t>=0&&!T[t].places.length)t--;
  if(t<0){render();return}
  var un=S.st[t]==='unusable';S.st[t]=null;S.t=t;
  if(un)seekP();else{S.p=T[t].places.length-1;S.dec[t][S.p]=null}}
 S.dirty=true;persist();render()}
function openFix(){if(S.t>=N)return;fixing=true;stopAudio();render()}
function endFix(save){var v=$('fixin')?$('fixin').value.trim():'';fixing=false;
 if(save){S.dec[S.t][S.p]='fix';S.fx[S.t][S.p]=v;advance()}else render()}
function lines(){var out=[];
 for(var t=0;t<N;t++){var P=T[t].places,fx=0,ot=0,ch=[],any=false;
  for(var p=0;p<P.length;p++){var d=S.dec[t][p];if(d){any=true;if(d==='fix')fx++;if(d==='other')ot++}
   ch.push(d?{c:d,f:d==='fix'?S.fx[t][p]:''}:null)}
  if(S.st[t]===null&&!any)continue;
  out.push(JSON.stringify({transcription_id:T[t].id,ref:refOf(t),status:S.st[t]===null?'en cours':S.st[t],places:P.length,fixed:fx,other_taken:ot,choices:ch}))}
 return out.join('\n')+(out.length?'\n':'')}
function save(){var txt=lines();
 try{var b=new Blob([txt],{type:'application/x-ndjson'}),u=URL.createObjectURL(b),a=document.createElement('a');
  a.href=u;a.download='heldout-ref.jsonl';document.body.appendChild(a);a.click();
  setTimeout(function(){URL.revokeObjectURL(u);a.remove()},500);S.dirty=false;persist();$('note').textContent='Enregistré dans Téléchargements.'}
 catch(e){$('note').textContent='Impossible d\u2019enregistrer.'}}
function loadText(s){var m={};s.split('\n').forEach(function(l){l=l.trim();if(!l)return;
  try{var o=JSON.parse(l);m[o.transcription_id]=o}catch(e){}});
 var ids=0;for(var u=0;u<N;u++)if(m[T[u].id])ids++;
 if(!ids){$('note').textContent='Aucune prise retrouvée.';return}
 if(hasProgress()&&!window.confirm('Ce fichier va remplacer votre avancement actuel. Continuer ?'))return;
 var c=0;for(var t=0;t<N;t++){var P=T[t].places,o=m[T[t].id];
  S.st[t]=P.length?null:'ok';for(var q=0;q<P.length;q++){S.dec[t][q]=null;S.fx[t][q]=''}
  if(!o||(typeof o.places==='number'&&o.places!==P.length))continue;c++;
  if(P.length)S.st[t]=o.status==='unusable'?'unusable':o.status==='ok'?'ok':null;
  for(var p=0;p<P.length;p++){var h=o.choices&&o.choices[p];
   S.dec[t][p]=h&&h.c?h.c:null;S.fx[t][p]=h&&h.f?h.f:''}}
 seek();S.dirty=false;persist();render();$('note').textContent=c+' prises retrouvées.'}
document.addEventListener('keydown',function(e){
 if(e.repeat){e.preventDefault();return}
 if((e.ctrlKey||e.metaKey)&&(e.key==='s'||e.key==='S')){e.preventDefault();save();return}
 if(e.ctrlKey||e.metaKey||e.altKey)return;
 if(e.target&&e.target.id==='fixin'){
  if(e.key==='Enter'){e.preventDefault();endFix(true)}else if(e.key==='Escape'){e.preventDefault();endFix(false)}
  return}
 var k=e.key;
 if(!started){started=true;render()}
 if(k===' '||k==='Spacebar'){e.preventDefault();if(mode==='whole'){stopAudio()}else playPlace()}
 else if(k==='Enter'){e.preventDefault();decide('ok')}
 else if(k==='2'){e.preventDefault();decide('other')}
 else if(k==='F2'||k==='e'||k==='E'){e.preventDefault();openFix()}
 else if(k==='Backspace'){e.preventDefault();back()}
 else if(k==='l'||k==='L'){e.preventDefault();playWhole()}
 else if(k==='u'||k==='U'){e.preventDefault();finish('unusable')}
});
window.addEventListener('beforeunload',function(e){if(S.dirty){e.preventDefault();e.returnValue=''}});
$('save').addEventListener('click',function(){save();this.blur()});
$('load').addEventListener('click',function(){$('file').click();this.blur()});
$('file').addEventListener('change',function(){var f=this.files&&this.files[0];if(!f)return;
 var r=new FileReader();r.onload=function(){loadText(String(r.result))};r.readAsText(f);this.value=''});
seek();restore();render();
})();
</script></main></body></html>
"""


def page_html(takes):
    out = []
    for t in takes:
        out.append({
            "id": t["id"], "n": len(t["places"]), "audio": t["audio"], "audio_s": round(t["audio_s"], 3),
            "words": [{"text": w["text"]} for w in t["words"]],
            "places": [{"lo": p["lo"], "hi": p["hi"], "text": p["text"], "other": p["other"],
                        "ts": round(p["ts"], 3), "ws": round(p["ws"], 3), "we": round(p["we"], 3),
                        "minp": round(p["minp"], 3)} for p in t["places"]],
        })
    blob = json.dumps({"takes": out}, ensure_ascii=False).replace("<", "\\u003c")
    return HTML.replace("__DATA__", blob)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--set", choices=("heldout", "all"), default="heldout")
    ap.add_argument("--data", default=DATA)
    ap.add_argument("--low-prob", type=float, default=0.6)
    ap.add_argument("--merge-gap", type=float, default=1.0)
    ap.add_argument("--margin", type=float, default=0.4)
    ap.add_argument("--out", help="page path (default: DATA\\heldout-unsure.html for heldout)")
    ap.add_argument("--page", action="store_true", help="with --set all, also write a page (needs --out)")
    a = ap.parse_args(argv)
    takes = load_takes(a)
    print("set: %s" % a.set)
    print_figures(figures(takes))
    if a.set == "heldout" or a.page:
        out = a.out or os.path.join(a.data, "heldout-unsure.html")
        with open(out, "w", encoding="utf-8") as f:
            f.write(page_html(takes))
        print("page written")
    return 0


if __name__ == "__main__":
    sys.exit(main())
