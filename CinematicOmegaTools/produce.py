#!/usr/bin/env python3
"""Cinematic OMEGA offline production pipeline. Uses existing FFmpeg; no downloads."""
import argparse, hashlib, json, math, os, re, shutil, struct, subprocess, sys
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
def execff(ff, args, log, cwd=None):
    cmd=[ff,'-nostdin','-hide_banner','-loglevel','error','-filter_threads','2','-y',*map(str,args)]
    with log.open('a',encoding='utf-8') as f:
        f.write('\n'+repr(cmd)+'\n'); f.flush()
        p=subprocess.run(cmd,stdout=f,stderr=f,timeout=3600,cwd=cwd)
    if p.returncode: raise RuntimeError('FFmpeg failed; inspect '+str(log))
def verify_video(ff,p,log):
    if not p.is_file() or p.stat().st_size<100: raise RuntimeError('Empty video')
    # Decode the entire generated file: verifies actual decodability, not artistic quality.
    execff(ff,['-v','error','-xerror','-threads','2','-i',p,'-map','0:v:0','-map','0:a?','-fps_mode','passthrough','-enc_time_base','demux','-f','null','-'],log)
def inspect_video(ff, path):
    probe=subprocess.run([ff,'-nostdin','-hide_banner','-i',str(path)],capture_output=True,text=True,timeout=20)
    duration=re.search(r'Duration: (\d+):(\d+):(\d+(?:\.\d+)?)',probe.stderr)
    if not duration or not re.search(r'Stream #[^\n]*Video:',probe.stderr):
        raise ValueError('No readable video stream in '+str(path))
    hh,mm,ss=map(float,duration.groups())
    return hh*3600+mm*60+ss,bool(re.search(r'Stream #[^\n]*Audio:',probe.stderr))
def contained(p, root):
    return p.resolve().is_relative_to(root.resolve())
def unity_timestamp(value):
    # Unity writes seven fractional digits. Python 3.10 accepts up to six.
    normalized=re.sub(r'(\.\d{6})\d+(?=Z$|[+-]\d\d:\d\d$)',r'\1',value)
    return datetime.fromisoformat(normalized.replace('Z','+00:00')).timestamp()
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
    args+=['-vf','fps=30,pad=ceil(iw/2)*2:ceil(ih/2)*2','-c:v','libx264','-threads','2','-preset','fast','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',output]
    execff(ff,args,log);verify_video(ff,output,log)
    return sum(durations),audio.is_file(),len(rows)
event_roles = {
    'native_speech_active': 1, 'native_ai_answer': 1,
    'native_wire_drawing': 2, 'native_wire_connected': 2, 'native_probe_pickup': 2,
    'native_power_activated': 3, 'native_probe_contact': 4, 'native_meter_stable': 5,
    'native_probe_lift': 5, 'native_probe_withdrawal': 6, 'native_probe_stowed': 6, 'native_level_completed': 7,
}
angle_roles = {'Wide': 0, 'Hero': 1, 'Orbit': 1, 'Left45': 1, 'Right45': 1, 'Macro': 1,
               'OverShoulder': 2, 'Hand': 2, 'Top': 3, 'Instrument': 5}
asset_fonts=Path(__file__).resolve().parents[1]/'Assets'/'My_Assets'/'_Project_Spark'/'Fonts'/'Oxanium'/'static'

def sequence(sources):
    segments=[]
    for src,duration,entry in sources:
        events=entry.get('moments',[])
        meter=next((e for e in events if e['name']=='native_meter_stable'),None)
        spoken=next((e for e in events if e['name']=='native_speech_active'),None)
        measurement_narrated=bool(meter and spoken and -.2<=spoken['time']-meter['time']<=4)
        choices={}
        for event in events:
            if measurement_narrated and event['name'] in ('native_speech_active','native_ai_answer'):
                continue
            role=event_roles.get(event['name'])
            if role is not None and 0 <= event['time'] < duration and role not in choices:
                choices[role]=event
        if not choices:
            segments.append((angle_roles.get(entry.get('angle'),3),src,0,duration,duration/2,entry))
            continue
        ordered=sorted(choices.items(),key=lambda item:item[1]['time'])
        for i,(role,event) in enumerate(ordered):
            at=event['time']
            start=0 if i==0 else (ordered[i-1][1]['time']+at)/2
            finish=duration if i+1==len(ordered) else (ordered[i+1][1]['time']+at)/2
            if finish-start>=.25:
                segment_info={**entry,'measurement_narrated':role==5 and measurement_narrated,
                              'lift_framed':any(e['name']=='native_probe_lift' and e.get('shot')=='Hand' for e in events)}
                segments.append((role,src,start,finish,at,segment_info))
    return sorted(segments,key=lambda x:(x[0],x[5]['manual'],not x[5]['authentic_adapter_attested'],str(x[1]),x[2]))

def make_cut(ff, sources, output, seconds, shape, log):
    w,h=shape
    selected=sequence(sources)
    # A short ad must not start or end in the middle of a native answer.
    def answer(x):
        return x[5].get('kind')=='ai' and any(e['name']=='native_ai_answer' for e in x[5].get('moments',[]))
    if seconds<30:
        quiet=[x for x in selected if not answer(x) and not (seconds<10 and x[5].get('measurement_narrated'))]
        if quiet:selected=quiet
    if seconds<=30 and len(selected)>max(1,seconds//3):
        limit=max(1,seconds//3)
        # Preserve one opening, character, action, result and closing beat before filling gaps.
        roles=set(); preferred=[]
        for segment in selected:
            if segment[0] not in roles:
                roles.add(segment[0]);preferred.append(segment)
        if len(preferred)>limit:
            preferred=sorted(preferred,key=lambda x:(x[0] not in (0,1,2,5,7),x[0]))[:limit]
        selected=sorted((preferred+[x for x in selected if x not in preferred])[:limit],
                        key=lambda x:(x[0],str(x[1]),x[2]))
    n=len(selected)
    work=output.parent/(output.stem+'_parts');work.mkdir()
    font=asset_fonts/'Oxanium-SemiBold.ttf'
    branded=font.is_file()
    if branded:
        shutil.copyfile(font,work/'title.ttf')
    credits=2.0 if branded else 0.0
    unallocated=seconds-credits
    limits={}
    voiced=next((i for i,x in enumerate(selected) if x[5].get('measurement_narrated') and x[5]['audio_stream_present']),None)
    if voiced is not None:
        _,_,start,finish,_,_=selected[voiced]
        limits[voiced]=min(finish-start,7,unallocated*.56)
        unallocated-=limits[voiced]
    if seconds>=30:
        for i,x in enumerate(selected):
            if answer(x) and x[3]-x[2]<=unallocated*.6:
                limits[i]=x[3]-x[2]
                unallocated-=limits[i]
    for i in sorted((j for j in range(n) if j not in limits),key=lambda j:selected[j][3]-selected[j][2]):
        limits[i]=min(selected[i][3]-selected[i][2],unallocated/(n-len(limits)))
        unallocated-=limits[i]
    has_audio=any(item[5]['audio_stream_present'] for item in selected)
    parts=[]
    framing=f'scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2:color=0x08131D,fps=30,setsar=1'
    if branded and h>w:
        framing+=f",drawtext=fontfile=title.ttf:text='SPARK':fontcolor=0x79eaff:fontsize={w//14}:x=(w-tw)/2:y=h*0.19"
        framing+=f",drawtext=fontfile=title.ttf:text='BEYOND THE CIRCUIT':fontcolor=white:fontsize={w//34}:x=(w-tw)/2:y=h*0.24"
        framing+=f",drawtext=fontfile=title.ttf:text='SARABIX Interactive':fontcolor=0xb8ccd6:fontsize={w//35}:x=(w-tw)/2:y=h*0.76"
    video=['-c:v','libx264','-threads','2','-preset','fast','-crf','19','-pix_fmt','yuv420p']
    silence=['-f','lavfi','-i','anullsrc=r=48000:cl=stereo']
    for i,(role,src,start,finish,highlight,entry) in enumerate(selected):
        dst=work/f'{i:03}.mp4'; length=limits[i]
        if length<=0: continue
        still=entry.get('measurement_still') if role==5 else None
        lead=0 if still else .45 if entry.get('measurement_narrated') else length*.45
        offset=max(start,min(finish-length,highlight-lead))
        args=['-threads','2','-ss',f'{offset:.3f}','-i',src]
        if has_audio and not entry['audio_stream_present']:args+=silence
        if still:
            # Keep the verified still through narration, then cut to the actual
            # withdrawal. The meter returns to OPEN when the first tip lifts.
            hold=length if entry.get('measurement_narrated') and not entry.get('lift_framed') else 1.35
            still_index=2 if has_audio and not entry['audio_stream_present'] else 1
            args+=['-loop','1','-framerate','30','-i',still,'-filter_complex_threads','1',
                   '-filter_complex',f"[0:v]{framing}[scene];[{still_index}:v]{framing}[reading];"
                   f"[scene][reading]overlay=shortest=1:enable='lt(t,{hold:.3f})'[picture]",'-map','[picture]']
        else:
            args+=['-map','0:v:0','-vf',framing]
        args+=['-t',f'{length:.3f}',*video]
        if has_audio:
            args+=['-map','0:a:0' if entry['audio_stream_present'] else '1:a:0',
                   '-af','aresample=async=1:first_pts=0,apad','-ac','2','-ar','48000','-c:a','aac','-b:a','192k']
        else:args+=['-an']
        execff(ff,[*args,dst],log,work);parts.append(dst)
    if branded:
        dst=work/'credits.mp4'
        lines=[('SPARK',w//12,.32,'0x79eaff'),('BEYOND THE CIRCUIT',w//28,.46,'white'),
               ('Engineering Beyond Imagination.',w//37,.58,'0xb8ccd6'),('SARABIX Interactive',w//40,.70,'0x79eaff')]
        typography=','.join(f"drawtext=fontfile=title.ttf:text='{label}':fontcolor={color}:fontsize={size}:x=(w-tw)/2:y=h*{y}" for label,size,y,color in lines)
        args=['-f','lavfi','-i',f'color=0x08131D:s={w}x{h}:r=30']
        if has_audio:args+=silence
        args+=['-map','0:v:0','-t',str(credits),'-vf',typography,*video]
        if has_audio:args+=['-map','1:a:0','-ac','2','-ar','48000','-c:a','aac','-b:a','192k']
        execff(ff,[*args,dst],log,work);parts.append(dst)
    manifest=work/'parts.ffconcat';manifest.write_text('ffconcat version 1.0\n'+'\n'.join('file '+quote_concat(x) for x in parts)+'\n',encoding='utf-8')
    execff(ff,['-f','concat','-safe','0','-i',manifest,'-c','copy','-movflags','+faststart',output],log);verify_video(ff,output,log)
    return {'source_audio_included':has_audio,'branded_end_card':branded,
            'verified_readout_insert':any(role==5 and entry.get('measurement_still') for role,_,_,_,_,entry in selected)}
def supported_moments(attempt):
    path=attempt/'moments.jsonl'
    if not path.is_file(): return []
    events=[json.loads(line) for line in path.read_text(encoding='utf-8-sig').splitlines() if line.strip()]
    start=next((x.get('realtime') for x in events if x.get('name')=='recording_started'),None)
    if start is None: return []
    return [{'name':e['name'],'time':e['realtime']-start,'shot':e.get('shot'),'utc':e.get('utc')}
            for e in events if e.get('name') in event_roles and isinstance(e.get('realtime'),(int,float)) and e['realtime']>=start]

def main():
    ap=argparse.ArgumentParser();ap.add_argument('--run',type=Path,required=True);ap.add_argument('--additional-run',type=Path,action='append',default=[]);ap.add_argument('--ffmpeg',default='ffmpeg');ap.add_argument('--include-manual',action='store_true');ap.add_argument('--no-cuts',action='store_true');a=ap.parse_args()
    ff=shutil.which(a.ffmpeg) or (str(Path(a.ffmpeg).resolve()) if Path(a.ffmpeg).is_file() else None)
    if not ff: raise SystemExit('FFmpeg not installed or not found. Install a trusted FFmpeg distribution and specify --ffmpeg.')
    run=a.run.resolve()
    # A process-owned lock is released by the OS even if an encoder is interrupted.
    with (run/'.omega-export.lock').open('a+b') as lock:
        lock.seek(0)
        try:
            if os.name=='nt':
                import msvcrt
                msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
            else:
                import fcntl
                fcntl.flock(lock.fileno(),fcntl.LOCK_EX|fcntl.LOCK_NB)
        except OSError as e:
            raise SystemExit('An export is already running for this production session.') from e
        return export(a,ff,run)

def export(a,ff,run):
    plan=read(run/'plan.json')
    if not isinstance(plan.get('jobs'),list): raise SystemExit('Invalid plan')
    inputs={run:plan}
    for root in a.additional_run:
        root=root.resolve()
        other=read(root/'plan.json')
        if not isinstance(other.get('jobs'),list): raise SystemExit('Invalid additional plan '+str(root))
        inputs[root]=other
    reserve=max(2,max(int(p.get('settings',{}).get('minimumFreeGB',2)) for p in inputs.values()))*1024**3
    def require_disk():
        if shutil.disk_usage(run).free<reserve: raise OSError('Disk reserve reached. Resume export after freeing space.')
    require_disk()
    out=run/'Marketing_Export';out.mkdir(exist_ok=True);out=out/('export_'+datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S_%f'));out.mkdir()
    for name in ['Raw_Gameplay','Multi_Angle','AI_Showcase','Trailers','Video_Ads','Screenshots','Play_Console','Feature_Graphics','Instagram_Reels','Shorts','YouTube']:(out/name).mkdir()
    log=out/'ffmpeg.log';report={'status':'running','runs':list(map(str,inputs)),'videos':[],'errors':[],'screenshots':[],'cuts':[],'blocked_jobs':[],'store_review_required':True,'notes':['Native evidence is asserted by the project adapter.','Cuts retain source game audio where available. Silent intervals contain no substitute music or speech.','Editor store screenshots are for device comparison and artwork review.']};write(out/'report.json',report)
    sources=[]; native=[]; screen_candidates=[]; seen=set()
    def native_first(p):
        try:
            r=read(p/'result.json');return (not (r.get('authentic') and not r.get('manual') and r.get('angle')=='Native' and r.get('status')=='Passed'),p.name)
        except Exception:return (True,p.name)
    jobs=((root,j) for root in inputs for j in sorted((root/'jobs').glob('*'),key=native_first))
    for root,jobdir in jobs:
        if not jobdir.is_dir() or not contained(jobdir,root): continue
        try:
            latest=read(jobdir/'result.json'); status=latest.get('status'); manual=bool(latest.get('manual'))
            if status in ('Blocked','Failed','Interrupted'):
                report['blocked_jobs'].append({'job':jobdir.name,'status':status,'reason':latest.get('reason')})
            if not (status=='Passed' and latest.get('evidence') and not manual or status=='Captured' and manual and a.include_manual): continue
            require_disk()
            matches=[]
            for attempt in sorted(jobdir.glob('attempt_*')):
                if not contained(attempt,jobdir):continue
                rp=attempt/'result.json'
                if rp.is_file():
                    r=read(rp)
                    if latest.get('attemptFolder') and latest['attemptFolder']!=attempt.name:continue
                    if r.get('startedUtc')==latest.get('startedUtc') and r.get('status')==status and r.get('revision')==latest.get('revision'):matches.append(attempt)
            if len(matches)!=1: raise ValueError('Latest result does not match one attempt')
            attempt=matches[0]; stem=jobdir.name
            if len(inputs)>1:
                stem=hashlib.sha256(str(root).encode()).hexdigest()[:8]+'_'+stem
            authentic=bool(latest.get('authentic')) and latest.get('angle')=='Native' and not manual and status=='Passed'
            dst=None
            if latest.get('captureMode')!='Screenshots':
                folder='AI_Showcase' if latest.get('kind')=='ai' else 'Multi_Angle' if latest.get('angle')!='Native' else 'Raw_Gameplay'
                dst=out/folder/(stem+'.mp4')
                take=latest.get('videoFile')
                if take:
                    path=attempt/take
                    if Path(take).name!=take or not contained(path,attempt): raise ValueError('Invalid Recorder video path')
                    verify_video(ff,path,log)
                    duration,audio=inspect_video(ff,path)
                    if latest.get('requestedAudio'):
                        # An empty AAC track can still be listed in an MP4 header.
                        probe=subprocess.run([ff,'-nostdin','-v','error','-i',str(path),'-map','0:a:0',
                                              '-frames:a','1','-f','s16le','pipe:1'],capture_output=True,timeout=25)
                        if not audio or probe.returncode or not probe.stdout:
                            write(jobdir/'rejected_audio.json',{'attemptFolder':attempt.name,'startedUtc':latest.get('startedUtc')})
                            raise ValueError('No decodable game audio. Recover this take before editing.')
                    shutil.copy2(path,dst)
                    frames=None
                else:
                    duration,audio,frames=encode(ff,attempt,dst,log)
                entry={'file':str(dst.relative_to(out)),'id':latest.get('id'),'kind':latest.get('kind'),'angle':latest.get('angle'),'duration_seconds':duration,'audio_stream_present':audio,'legacy_png_samples':frames,'rendered_fps_observed':latest.get('renderedFps'),'target_fps':latest.get('targetFps'),'moments':supported_moments(attempt),'authentic_adapter_attested':authentic,'manual':manual,'origin':'Unity Editor'}
                report['videos'].append(entry);sources.append((dst,duration,entry))
                if authentic:native.append((dst,duration,entry))
            scores={r['file']:r for r in (json.loads(x) for x in (attempt/'frames.jsonl').read_text(encoding='utf-8-sig').splitlines() if x.strip())}
            stable=next((e for e in entry['moments'] if e['name']=='native_meter_stable' and e.get('shot')=='Instrument'),None) if dst else None
            stable_utc=unity_timestamp(stable['utc']) if stable and stable.get('utc') else None
            stable_candidates=[]
            for p in sorted((attempt/'screenshots').glob('*.png')):
                if not contained(p,attempt) or not scores.get(p.name,{}).get('accepted'):continue
                w,h=png_size(p); digest=hashlib.sha256(p.read_bytes()).hexdigest()
                if digest in seen:continue
                seen.add(digest); dest=out/'Screenshots'/(stem+'_'+p.name);shutil.copy2(p,dest)
                r=scores[p.name]; quality=float(r.get('variance',0))+float(r.get('edge',0))
                report['screenshots'].append({'file':str(dest.relative_to(out)),'width':w,'height':h,'id':latest.get('id'),'native':authentic,'quality_proxy':quality,'origin':'Unity Game View still'})
                if stable_utc is not None:
                    # The PNG timer starts before Recorder initialization. Use the common UTC
                    # clock so a last pre-contact frame cannot become the reading insert.
                    written=p.stat().st_mtime
                    if 0<=written-stable_utc<=.35:stable_candidates.append((written,dest))
                if authentic and min(w,h)>=720 and (w*9==h*16 or w*16==h*9) and max(w,h)<=3840:
                    screen_candidates.append((quality,dest,latest.get('id')))
            if dst:
                if stable_candidates:
                    entry['measurement_still']=str(min(stable_candidates)[1])
                moments=[e for e in entry['moments'] if e.get('shot') and e['shot']!='held_previous_shot'
                         and 0<=e['time']<duration]
                if not moments and latest.get('captureMode')=='Video':
                    moments=[{'name':'composition','time':duration*.5}]
                unique_events=set()
                for event in moments:
                    if event['name'] in unique_events or len(unique_events)>=5:continue
                    unique_events.add(event['name'])
                    at=min(event['time']+.12,duration-.05)
                    name=re.sub(r'[^a-z0-9_-]','_',event['name'].lower())
                    image=out/'Screenshots'/f'{stem}_{name}.png'
                    execff(ff,['-ss',f'{max(0,at):.3f}','-threads','2','-i',dst,'-frames:v','1','-update','1',image],log)
                    w,h=png_size(image)
                    report['screenshots'].append({'file':str(image.relative_to(out)),'width':w,'height':h,'id':latest.get('id'),
                        'native':authentic,'origin':'Unity Recorder frame','event':event['name'],'time_seconds':at})
        except Exception as e:report['errors'].append({'job':jobdir.name,'error':str(e)})
        write(out/'report.json',report)
    # Prefer one unique level/ability first; fill remaining slots from other approved shots.
    picked=[];ids=set()
    for score,p,i in sorted(screen_candidates,key=lambda x:x[0],reverse=True):
        if i not in ids and len(picked)<8:picked.append(p);ids.add(i)
    for score,p,i in sorted(screen_candidates,key=lambda x:x[0],reverse=True):
        if p not in picked and len(picked)<8:picked.append(p)
    for i,p in enumerate(picked,1):shutil.copy2(p,out/'Play_Console'/f'{i:02}_{p.name}')
    report['play_console_candidate_count']=len(picked)
    # Rough cuts never mix manual with native unless explicitly requested; store preview uses native only.
    if not a.no_cuts:
        def rank(items):
            # first native level from each ID, then other angles/AI; do not falsely label short clips full length.
            return sorted(items,key=lambda x:(x[2]['manual'],not x[2]['authentic_adapter_attested'],x[2]['kind']!='level',str(x[2]['id'])))
        ranked=rank(sources)
        for name,secs,shape,items in [('Trailers/launch_60s.mp4',60,(1920,1080),ranked),('Trailers/ai_showcase_30s.mp4',30,(1920,1080),rank([x for x in sources if x[2]['kind']=='ai'])),('Instagram_Reels/reel_15s.mp4',15,(1080,1920),ranked),('Shorts/showcase_30s.mp4',30,(1080,1920),ranked),('Video_Ads/bumper_6s.mp4',6,(1920,1080),ranked),('Video_Ads/ad_15s_square.mp4',15,(1080,1080),ranked),('YouTube/ad_30s_landscape.mp4',30,(1920,1080),ranked),('Play_Console/preview_60s.mp4',60,(1920,1080),rank(native))]:
            if not items:continue
            try:
                require_disk()
                edit=make_cut(ff,items,out/name,secs,shape,log)
                actual,audio=inspect_video(ff,out/name)
                report['cuts'].append({'file':name,'target_seconds':secs,'actual_seconds':actual,'short_of_target':actual+.15<secs,'audio_stream_present':audio,**edit})
            except Exception as e:report['errors'].append({'cut':name,'error':str(e)})
    if picked:
        try:
            dst=out/'Feature_Graphics'/'feature_graphic_candidate_1024x500.png';execff(ff,['-i',picked[0],'-vf','scale=1024:500:force_original_aspect_ratio=decrease,pad=1024:500:(ow-iw)/2:(oh-ih)/2','-frames:v','1',dst],log)
            if png_size(dst)!=(1024,500):raise ValueError('Wrong feature graphic dimensions')
            report['notes'].append('Feature graphic candidate preserves the screenshot composition. Branding and store review are still required.')
        except Exception as e:report['errors'].append({'graphic':str(e)})
    available=bool(sources or report['screenshots'])
    report['status']='partial' if report['errors'] else 'exported' if available else 'no_eligible_footage';write(out/'report.json',report);write(out.parent/'report.json',{'latest_export':str(out),'status':report['status'],'report':str(out/'report.json')});print(out);return 1 if report['errors'] or not available else 0
if __name__=='__main__':sys.exit(main())
