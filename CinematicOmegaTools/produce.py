#!/usr/bin/env python3
"""Cinematic OMEGA offline production pipeline. Uses existing FFmpeg; no downloads."""
import argparse, hashlib, json, math, os, shutil, struct, subprocess, sys, time
from pathlib import Path
from datetime import datetime, timezone

def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))
def write(p, data):
    tmp=p.with_suffix(p.suffix+'.tmp'); tmp.write_text(json.dumps(data,indent=2),encoding='utf-8'); tmp.replace(p)
def png_size(p):
    with p.open('rb') as f: h=f.read(24)
    if len(h)!=24 or h[:8]!=b'\x89PNG\r\n\x1a\n' or h[12:16]!=b'IHDR': raise ValueError('invalid PNG '+str(p))
    return struct.unpack('>II',h[16:24])
def quote_concat(p):
    return "'"+str(p.resolve()).replace('\\','/').replace("'","'\\''")+"'"
def execff(ff, args, log):
    cmd=[ff,'-nostdin','-hide_banner','-loglevel','error','-y',*map(str,args)]
    with log.open('a',encoding='utf-8') as f:
        f.write('\n'+repr(cmd)+'\n'); f.flush()
        p=subprocess.run(cmd,stdout=f,stderr=f,timeout=3600)
    if p.returncode: raise RuntimeError('FFmpeg failed; inspect '+str(log))
def verify_video(ff,p,log):
    if not p.is_file() or p.stat().st_size<100: raise RuntimeError('Empty video')
    # Decode the entire generated file: verifies actual decodability, not artistic quality.
    execff(ff,['-v','error','-xerror','-i',p,'-map','0:v:0','-f','null','-'],log)
def contained(p, root):
    return p.resolve().is_relative_to(root.resolve())
def encode(ff, attempt, output, log):
    rows=[json.loads(x) for x in (attempt/'frames.jsonl').read_text(encoding='utf-8-sig').splitlines() if x.strip()]
    if not rows: raise ValueError('No frame index')
    files=[]; stamps=[]; size=None
    for r in rows:
        n=r['file']; t=float(r['time']); p=attempt/'frames'/n
        if Path(n).name!=n or not contained(p,attempt/'frames') or not p.is_file() or not math.isfinite(t): raise ValueError('Invalid frame path/time')
        if stamps and t<stamps[-1]: raise ValueError('Non-monotonic frame time')
        s=png_size(p)
        if size and s!=size: raise ValueError('Resolution changed')
        size=s; files.append(p);stamps.append(t)
    durations=[max(.04, min(10,b-a)) for a,b in zip(stamps,stamps[1:])]
    durations.append(durations[-1] if durations else .1)
    manifest=output.with_suffix('.ffconcat'); lines=['ffconcat version 1.0']
    for p,d in zip(files,durations): lines.extend(['file '+quote_concat(p),f'duration {d:.6f}'])
    lines.append('file '+quote_concat(files[-1]));manifest.write_text('\n'.join(lines)+'\n',encoding='utf-8')
    args=['-f','concat','-safe','0','-i',manifest]
    audio=attempt/'audio.wav'
    if audio.is_file() and contained(audio,attempt): args+=['-i',audio,'-map','0:v:0','-map','1:a:0','-c:a','aac','-b:a','192k','-af','apad','-shortest']
    else: args+=['-an']
    args+=['-vf','fps=30,pad=ceil(iw/2)*2:ceil(ih/2)*2','-c:v','libx264','-preset','fast','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',output]
    execff(ff,args,log);verify_video(ff,output,log)
    return sum(durations),audio.is_file(),len(rows)
def make_cut(ff, sources, output, seconds, shape, log):
    # Select short verified clips, normalize framing without cropping gameplay UI, preserve order.
    w,h=shape; n=min(len(sources),max(1,seconds//3)); selected=sources[:n]; each=seconds/n
    work=output.parent/(output.stem+'_parts');work.mkdir()
    parts=[]
    for i,(src,duration,_) in enumerate(selected):
        dst=work/f'{i:03}.mp4'; length=min(each,duration)
        execff(ff,['-i',src,'-t',f'{length:.3f}','-an','-vf',f'scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,fps=30,setsar=1','-c:v','libx264','-preset','fast','-crf','21','-pix_fmt','yuv420p',dst],log);parts.append(dst)
    manifest=work/'parts.ffconcat';manifest.write_text('ffconcat version 1.0\n'+'\n'.join('file '+quote_concat(x) for x in parts)+'\n',encoding='utf-8')
    execff(ff,['-f','concat','-safe','0','-i',manifest,'-c','copy','-movflags','+faststart',output],log);verify_video(ff,output,log)
    return round(sum(min(each,x[1]) for x in selected),2)
def main():
    ap=argparse.ArgumentParser();ap.add_argument('--run',type=Path,required=True);ap.add_argument('--ffmpeg',default='ffmpeg');ap.add_argument('--include-manual',action='store_true');ap.add_argument('--no-cuts',action='store_true');a=ap.parse_args()
    ff=shutil.which(a.ffmpeg) or (str(Path(a.ffmpeg).resolve()) if Path(a.ffmpeg).is_file() else None)
    if not ff: raise SystemExit('FFmpeg not installed or not found. Install a trusted FFmpeg distribution and specify --ffmpeg.')
    run=a.run.resolve();plan=read(run/'plan.json');
    if not isinstance(plan.get('jobs'),list): raise SystemExit('Invalid plan')
    out=run/'Marketing_Export';out.mkdir(exist_ok=True);out=out/('export_'+datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S_%f'));out.mkdir()
    for name in ['Video_Masters','Trailers','Ads','Screenshot_Candidates','Play_Console_Candidates','Press_Kit']:(out/name).mkdir()
    log=out/'ffmpeg.log';report={'status':'running','run':str(run),'videos':[],'errors':[],'screenshots':[],'cuts':[],'store_review_required':True,'notes':['Native evidence is asserted by the project adapter, not independently certified here.','Marketing edits are silent rough cuts; audio masters may be present separately.','Store screenshots are candidates, not published or policy-certified.','No synthetic gameplay or inferred objective completion.']};write(out/'report.json',report)
    sources=[]; native=[]; screen_candidates=[]; seen=set()
    def native_first(p):
        try:
            r=read(p/'result.json');return (not (r.get('authentic') and not r.get('manual') and r.get('angle')=='Native' and r.get('status')=='Passed'),p.name)
        except Exception:return (True,p.name)
    for jobdir in sorted((run/'jobs').glob('*'),key=native_first):
        if not jobdir.is_dir() or not contained(jobdir,run): continue
        try:
            latest=read(jobdir/'result.json'); status=latest.get('status'); manual=bool(latest.get('manual'))
            if not (status=='Passed' and latest.get('evidence') and not manual or status=='Captured' and manual and a.include_manual): continue
            matches=[]
            for attempt in sorted(jobdir.glob('attempt_*')):
                if not contained(attempt,jobdir):continue
                rp=attempt/'result.json'
                if rp.is_file():
                    r=read(rp)
                    if r.get('startedUtc')==latest.get('startedUtc') and r.get('status')==status:matches.append(attempt)
            if len(matches)!=1: raise ValueError('Latest result does not match one attempt')
            attempt=matches[0]; stem=jobdir.name; dst=out/'Video_Masters'/(stem+'.mp4')
            duration,audio,frames=encode(ff,attempt,dst,log)
            authentic=bool(latest.get('authentic')) and latest.get('angle')=='Native' and not manual and status=='Passed'
            entry={'file':str(dst.relative_to(out)),'id':latest.get('id'),'kind':latest.get('kind'),'angle':latest.get('angle'),'duration_estimate':duration,'audio_supplied':audio,'sampled_frames':frames,'authentic_adapter_attested':authentic,'manual':manual}
            report['videos'].append(entry);sources.append((dst,duration,entry))
            if authentic:native.append((dst,duration,entry))
            scores={r['file']:r for r in (json.loads(x) for x in (attempt/'frames.jsonl').read_text(encoding='utf-8-sig').splitlines() if x.strip())}
            for p in sorted((attempt/'screenshots').glob('*.png')):
                if not contained(p,attempt) or not scores.get(p.name,{}).get('accepted'):continue
                w,h=png_size(p); digest=hashlib.sha256(p.read_bytes()).hexdigest()
                if digest in seen:continue
                seen.add(digest); dest=out/'Screenshot_Candidates'/(stem+'_'+p.name);shutil.copy2(p,dest)
                r=scores[p.name]; quality=float(r.get('variance',0))+float(r.get('edge',0))
                report['screenshots'].append({'file':str(dest.relative_to(out)),'width':w,'height':h,'id':latest.get('id'),'native':authentic,'quality_proxy':quality})
                # Preserve original screenshot pixels; use only verified native 16:9 or 9:16 HD captures.
                if authentic and ((w>=1920 and h>=1080 and w*9==h*16) or (w>=1080 and h>=1920 and w*16==h*9)) and max(w,h)<=3840:screen_candidates.append((quality,dest,latest.get('id')))
        except Exception as e:report['errors'].append({'job':jobdir.name,'error':str(e)})
        write(out/'report.json',report)
    # Prefer one unique level/ability first; fill remaining slots from other approved shots.
    picked=[];ids=set()
    for score,p,i in sorted(screen_candidates,key=lambda x:x[0],reverse=True):
        if i not in ids and len(picked)<8:picked.append(p);ids.add(i)
    for score,p,i in sorted(screen_candidates,key=lambda x:x[0],reverse=True):
        if p not in picked and len(picked)<8:picked.append(p)
    for i,p in enumerate(picked,1):shutil.copy2(p,out/'Play_Console_Candidates'/f'{i:02}_{p.name}')
    report['play_console_candidate_count']=len(picked)
    # Rough cuts never mix manual with native unless explicitly requested; store preview uses native only.
    if not a.no_cuts:
        def rank(items):
            # first native level from each ID, then other angles/AI; do not falsely label short clips full length.
            return sorted(items,key=lambda x:(x[2]['manual'],not x[2]['authentic_adapter_attested'],x[2]['kind']!='level',str(x[2]['id'])))
        for name,secs,shape,items in [('Trailers/launch_60s.mp4',60,(1920,1080),rank(sources)),('Trailers/ai_showcase_30s.mp4',30,(1920,1080),rank([x for x in sources if x[2]['kind']=='ai'])),('Ads/ad_15s_vertical.mp4',15,(1080,1920),rank(sources)),('Ads/ad_6s_square.mp4',6,(1080,1080),rank(sources)),('Ads/ad_30s_landscape.mp4',30,(1920,1080),rank(sources)),('Play_Console_Candidates/preview_60s.mp4',60,(1920,1080),rank(native))]:
            if not items:continue
            try: actual=make_cut(ff,items,out/name,secs,shape,log);report['cuts'].append({'file':name,'target_seconds':secs,'available_seconds_estimate':actual,'silent_rough_cut':True})
            except Exception as e:report['errors'].append({'cut':name,'error':str(e)})
    if picked:
        try:
            dst=out/'Press_Kit'/'feature_graphic_candidate_1024x500.png';execff(ff,['-i',picked[0],'-vf','scale=1024:500:force_original_aspect_ratio=increase,crop=1024:500','-frames:v','1',dst],log)
            if png_size(dst)!=(1024,500):raise ValueError('Wrong feature graphic dimensions')
            report['notes'].append('Feature graphic candidate is a cropped genuine image; branding, crop and store review still required.')
        except Exception as e:report['errors'].append({'graphic':str(e)})
    report['status']='partial' if report['errors'] else 'exported' if sources else 'no_eligible_footage';write(out/'report.json',report);write(out.parent/'report.json',{'latest_export':str(out),'status':report['status'],'report':str(out/'report.json')});print(out);return 1 if report['errors'] or not sources else 0
if __name__=='__main__':sys.exit(main())
