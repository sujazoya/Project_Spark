"""Offline synthetic media fixture; NOT game evidence. Requires FFmpeg with libx264."""
import json, os, shutil, struct, subprocess, sys, tempfile, zlib
from pathlib import Path

def png(p,w,h,phase):
    def chunk(t,d):return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    rows=[]
    for y in range(24):
        row=b''.join(bytes(((x//60*31+phase*23)%256,(y*47+phase*11)%256,((x+y*45)//90*19)%256)) for x in range(w))
        rows.append((b'\x00'+row)*45)
    p.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(rows)))+chunk(b'IEND',b''))
def main():
    ff=os.environ.get('SPARK_OMEGA_TEST_FFMPEG') or shutil.which('ffmpeg');assert ff,'FFmpeg missing'
    tool=Path(__file__).resolve().parents[1]/'produce.py'
    with tempfile.TemporaryDirectory(prefix='omega_SYNTHETIC_TEST_') as tmp:
        root=Path(tmp);(root/'plan.json').write_text(json.dumps({'jobs':[]}));jobs=root/'jobs';jobs.mkdir()
        for name,status,manual in [('fixture_pass','Passed',False),('fixture_blocked','Blocked',False),('fixture_manual','Captured',True)]:
            job=jobs/name;attempt=job/'attempt_test';(attempt/'frames').mkdir(parents=True);(attempt/'screenshots').mkdir()
            result={'status':status,'manual':manual,'authentic':not manual,'angle':'Native','kind':'level' if not manual else 'manual','id':name,'evidence':'SYNTHETIC TEST ONLY','startedUtc':'fixture'}
            for p in [job/'result.json',attempt/'result.json']:p.write_text(json.dumps(result))
            rows=[]
            for i in range(3):
                n=f'frame_{i:06}.png';p=attempt/'frames'/n;png(p,1920,1080,i);shutil.copy2(p,attempt/'screenshots'/n);rows.append({'file':n,'time':i*.15,'accepted':True,'mean':.4,'variance':.07,'edge':.08})
            (attempt/'frames.jsonl').write_text('\n'.join(map(json.dumps,rows)))
        subprocess.run([sys.executable,str(tool),'--run',str(root),'--ffmpeg',ff],check=True)
        pointer=json.loads((root/'Marketing_Export'/'report.json').read_text());report=json.loads(Path(pointer['report']).read_text())
        assert report['status']=='exported',report['errors'];assert len(report['videos'])==1;assert report['videos'][0]['id']=='fixture_pass';assert report['play_console_candidate_count']==3;assert len(report['cuts'])==7;assert all(x['short_of_target'] for x in report['cuts']);assert (Path(pointer['latest_export'])/'Feature_Graphics'/'feature_graphic_candidate_1024x500.png').is_file()
        subprocess.run([sys.executable,str(tool),'--run',str(root),'--ffmpeg',ff,'--include-manual','--no-cuts'],check=True)
        pointer=json.loads((root/'Marketing_Export'/'report.json').read_text());report=json.loads(Path(pointer['report']).read_text());assert len(report['videos'])==2;assert report['play_console_candidate_count']==3
        assert report['blocked_jobs'][0]['status']=='Blocked'
        print('PASS: legacy frame fixture encoded, blocked/manual excluded by default, seven cuts decoded, three store screenshot candidates, feature graphic, explicit manual opt-in. No Unity/game action in this fixture.')
if __name__=='__main__':main()
