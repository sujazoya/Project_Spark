"""Spark V3 offline original-asset recovery. Python 3.9+, standard library only."""
import argparse, collections, csv, hashlib, json, os, re, sys, uuid, shutil
from pathlib import Path

MISSING = re.compile(r"Missing Prefab Asset: '(.+?) \(Missing Prefab with guid: ([0-9a-fA-F]{32})\)'")
GUID = re.compile(rb'^guid:\s*([0-9a-fA-F]{32})\s*$', re.M)

def digest(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024), b''): h.update(b)
    return h.hexdigest()

def guid(p):
    m=GUID.search(p.read_bytes())
    return m.group(1).decode().lower() if m else ''

def reparse(p):
    return p.is_symlink() or bool(getattr(p.lstat(), 'st_file_attributes',0)&0x400)

def walk(root):
    def fail(e): raise e
    for d, dirs, files in os.walk(root, followlinks=False, onerror=fail):
        dirs[:] = [x for x in dirs if not reparse(Path(d)/x)]
        for x in files:
            p=Path(d)/x
            if not reparse(p): yield p

def safe_dest(root, rel):
    rel=Path(rel)
    if rel.is_absolute() or '..' in rel.parts or not rel.parts: raise ValueError('Unsafe relative path')
    p=root
    for part in rel.parts:
        p=p/part
        if os.path.lexists(p) and reparse(p): raise ValueError('Reparse point in target: '+str(p))
    return p

def asset_index(root, names, wanted):
    found=collections.defaultdict(list); byname=collections.defaultdict(list)
    for p in walk(root):
        if p.suffix.lower()=='.meta':
            g=guid(p)
            if g in wanted: found[g].append(p)
        elif p.suffix.lower() in ('.prefab','.fbx','.obj','.glb','.gltf') and p.stem.casefold() in names:
            byname[p.stem.casefold()].append(str(p))
    return found,byname

def missing_from(log):
    out=collections.defaultdict(set)
    with log.open(encoding='utf-8-sig',errors='replace') as f:
        for line in f:
            for name,g in MISSING.findall(line): out[g.lower()].add(name)
    return out

def save(p,data):
    tmp=p.with_suffix('.tmp'); tmp.write_text(json.dumps(data,indent=2),encoding='utf-8'); os.replace(tmp,p)

def plan(root, log, backups, inventory, report=None):
    missing=missing_from(log) if log else collections.defaultdict(set)
    if report:
        data=json.loads(report.read_text(encoding='utf-8-sig'))
        for finding in data.get('findings', []):
            key=finding.get('guid') or ''
            if finding.get('code') == 'MISSING_PREFAB_GUID' and re.fullmatch('[0-9a-fA-F]{32}', key):
                missing[key.lower()].add(finding['asset'])
    names={n.casefold() for ns in missing.values() for n in ns}
    assets=root/'Assets'; current, byname=asset_index(assets,names,missing)
    # Include embedded packages for collision detection; registry cache is diagnostic only.
    if (root/'Packages').is_dir():
        embedded,_=asset_index(root/'Packages',set(),missing)
        for k,v in embedded.items(): current[k].extend(v)
    if (root/'Library'/'PackageCache').is_dir():
        cache,_=asset_index(root/'Library'/'PackageCache',set(),missing)
        for k,v in cache.items(): current[k].extend(v)
    backup_index=collections.defaultdict(list)
    for b in backups:
        b=b.resolve(); a=b/'Assets' if (b/'Assets').is_dir() else b
        if a.name.lower()!='assets' or not a.is_dir() or a==assets or reparse(a): raise ValueError('Backup must be a separate Unity project or its Assets directory: '+str(b))
        hits,_=asset_index(a,set(),missing)
        for g,paths in hits.items():
            for m in paths: backup_index[g].append((a,m))
    rows=[]; ops=[]
    for g,ns in sorted(missing.items()):
        candidates=[]; reasons=[]
        for a,m in backup_index[g]:
            asset=m.with_suffix('')
            if asset.suffix.lower()!='.prefab' or not asset.is_file() or reparse(asset):
                reasons.append(str(m)+' (not an intact prefab pair)'); continue
            rel=asset.relative_to(a); dst=safe_dest(assets,rel); dm=Path(str(dst)+'.meta')
            if os.path.lexists(dst) or os.path.lexists(dm): reasons.append(str(m)+' (destination occupied)'); continue
            candidates.append(dict(guid=g,source=str(asset),meta=str(m),relative=str(rel),asset_sha=digest(asset),meta_sha=digest(m)))
        # Equivalent copies at same path are one candidate; differing copies are ambiguous.
        uniq={ (x['relative'].casefold(),x['asset_sha'],x['meta_sha']):x for x in candidates }
        status='UNRESOLVED'
        if current[g]: status='GUID_PRESENT_CHECK_IMPORT'
        elif len(uniq)>1 or (uniq and reasons): status='AMBIGUOUS_BACKUP'
        elif len(uniq)==1:
            status='EXACT_BACKUP_CANDIDATE'; ops.append(next(iter(uniq.values())))
        elif reasons: status='UNSAFE_BACKUP_CANDIDATE'
        matches=sorted({p for n in ns for p in byname[n.casefold()]})
        rows.append(dict(guid=g,names='; '.join(sorted(ns)),status=status,current_guid_paths='; '.join(map(str,current[g])),name_candidates='; '.join(matches),backup_candidates='; '.join(str(x['source']) for x in candidates),notes='; '.join(reasons)))
    # Never allow distinct GUIDs to claim same path.
    counts=collections.Counter(x['relative'].casefold() for x in ops)
    ops=[x for x in ops if counts[x['relative'].casefold()]==1]
    allowed={x['guid'] for x in ops}
    for row in rows:
        if row['status']=='EXACT_BACKUP_CANDIDATE' and row['guid'] not in allowed: row['status']='DESTINATION_COLLISION'
    hints=[]
    for folder in inventory:
        if not folder.is_dir(): continue
        for p in walk(folder):
            if re.search(r'(?i)(?:L109|level[_ -]?109|TRX17)',p.name) and p.suffix.lower() in ('.cs','.zip','.unitypackage','.fbx','.obj','.glb','.prefab','.unity','.json'):
                hints.append(str(p))
    return rows,ops,sorted(set(hints))

def rollback(root, journal):
    data=json.loads(journal.read_text(encoding='utf-8'))
    if data['project']!=str(root): raise ValueError('Journal belongs to another project')
    # Only entries explicitly prepared before exclusive creation; refuse edited pairs.
    for e in data['entries']:
        for rel,sha in e['files']:
            dst=safe_dest(root/'Assets',rel)
            if dst.exists() and (not dst.is_file() or digest(dst)!=sha): raise ValueError('Rollback refused; modified destination: '+str(dst))
    for e in reversed(data['entries']):
        for rel,sha in reversed(e['files']):
            dst=safe_dest(root/'Assets',rel)
            if dst.exists(): dst.unlink()
    data['state']='ROLLED_BACK'; save(journal,data)

def apply(root, ops, out):
    if not ops: return None
    journal=out/'transaction.json'; stage=out/'staged'; stage.mkdir()
    # Stage every pair and check source before any project changes.
    for i,e in enumerate(ops):
        for key,sha,ext in [('source','asset_sha','.prefab'),('meta','meta_sha','.meta')]:
            src=Path(e[key]); dest=stage/(str(i)+ext); shutil.copyfile(src,dest)
            if digest(dest)!=e[sha]: raise ValueError('Backup changed: '+str(src))
        if guid(stage/(str(i)+'.meta'))!=e['guid']: raise ValueError('Backup GUID mismatch')
    state={'project':str(root),'state':'APPLYING','entries':[]}; save(journal,state)
    try:
        for i,e in enumerate(ops):
            rel=e['relative']; files=[[rel,e['asset_sha']],[rel+'.meta',e['meta_sha']]]
            targets=[safe_dest(root/'Assets',r) for r,h in files]
            if any(os.path.lexists(t) for t in targets): raise ValueError('Destination occupied')
            # Intent is persisted before links. Hard link is exclusive, never overwrites.
            targets[0].parent.mkdir(parents=True,exist_ok=True)
            state['entries'].append({'files':files}); save(journal,state)
            for ext,dst in zip(('.prefab','.meta'),targets): os.link(stage/(str(i)+ext),dst)
            # Remove staging links; retained source backups are external.
            for ext in ('.prefab','.meta'): (stage/(str(i)+ext)).unlink()
            if any(digest(t)!=h for t,(_,h) in zip(targets,files)): raise ValueError('Restoration checksum mismatch')
        state['state']='RESTORED_PENDING_UNITY_AUDIT'; save(journal,state)
    except BaseException:
        rollback(root,journal); raise
    return journal

def main():
    p=argparse.ArgumentParser(); p.add_argument('--project',type=Path,required=True); p.add_argument('--log',type=Path); p.add_argument('--report',type=Path); p.add_argument('--backup',type=Path,action='append',default=[]); p.add_argument('--inventory',type=Path,action='append',default=[]); p.add_argument('--apply',action='store_true'); p.add_argument('--rollback',type=Path)
    args=p.parse_args(); root=args.project.resolve()
    if not (root/'ProjectSettings'/'ProjectVersion.txt').is_file() or not (root/'Assets').is_dir(): raise ValueError('Invalid Unity project')
    if (args.apply or args.rollback) and (root/'Temp'/'UnityLockfile').exists():
        raise ValueError('Close Unity normally before changing assets')
    base=root/'Builds'/'SparkSmartBuild'/'Recovery'; base.mkdir(parents=True,exist_ok=True)
    if args.rollback:
        j=args.rollback.resolve()
        if base.resolve() not in j.parents or j.name!='transaction.json': raise ValueError('Use a recovery transaction journal from this project')
        if json.loads(j.read_text(encoding='utf-8'))['state']=='ROLLED_BACK': raise ValueError('Already rolled back')
        rollback(root,j); print('Rollback complete. Reaudit before building.'); return
    if args.apply:
        for old in base.glob('*/transaction.json'):
            if json.loads(old.read_text(encoding='utf-8'))['state']=='APPLYING': raise ValueError('Interrupted recovery: inspect and roll back '+str(old))
    if args.apply and not args.backup: raise ValueError('--apply requires explicit trusted backup roots')
    log=args.log
    if not log and not args.report:
        logs=list((root/'Builds'/'SparkSmartBuild'/'Certification'/'Sessions').glob('*/Audit.log'))
        if not logs: raise ValueError('No Audit.log found; run Audit first')
        log=max(logs,key=lambda x:x.stat().st_mtime)
    out=base/uuid.uuid4().hex; out.mkdir(); print('Source log:',log)
    rows,ops,hints=plan(root,log,args.backup,args.inventory,args.report)
    with (out/'MissingAssets.csv').open('w',newline='',encoding='utf-8-sig') as f:
        fields=['guid','names','status','current_guid_paths','name_candidates','backup_candidates','notes']; w=csv.DictWriter(f,fieldnames=fields); w.writeheader(); w.writerows(rows)
    summary=dict(log=str(log),audit_report=str(args.report) if args.report else None,missing_guids=len(rows),statuses=dict(collections.Counter(x['status'] for x in rows)),restore_candidates=len(ops),inventory_hints=hints,operations=ops)
    # Classify secondary log symptoms without treating them as confirmed root causes.
    patterns={'duplicate_menu': 'Cannot add menu item', 'assembly_reference': 'has no target assembly definition', 'graphics_upload': 'upload buffer was too small', 'oom': 'outofmemoryexception'}
    diagnostic={k:[] for k in patterns}
    if log:
        with log.open(encoding='utf-8-sig',errors='replace') as f:
            for line in f:
                for k,needle in patterns.items():
                    if needle.casefold() in line.casefold() and line.strip() not in diagnostic[k]: diagnostic[k].append(line.strip())
    summary['log_diagnostics']=diagnostic
    save(out/'RecoveryPlan.json',summary); print(json.dumps({k:v for k,v in summary.items() if k not in ('operations','inventory_hints')},indent=2)); print('Report:',out)
    if args.apply:
        journal=apply(root,ops,out)
        print('Transaction:',journal or 'No safe original pairs found; nothing changed.')
    if not rows: print('No matching missing-prefab log entries; not proof of project integrity.')

if __name__=='__main__':
    try: main()
    except Exception as e: print('RECOVERY ERROR:',e,file=sys.stderr); sys.exit(1)
