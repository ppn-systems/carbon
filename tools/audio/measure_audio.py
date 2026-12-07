
import subprocess,sys,os,glob,json,re,numpy as np
from scipy.signal import welch
root=sys.argv[1] if len(sys.argv)>1 else os.path.join(os.path.dirname(__file__),"..","..","resources","audio")
out=sys.argv[2] if len(sys.argv)>2 else "audio_measurements.csv"
rows=[]
for f in sorted(glob.glob(root+"/**/*.ogg",recursive=True)):
    p=subprocess.run(["ffprobe","-v","error","-show_entries","stream=sample_rate,channels:format=duration","-of","json",f],capture_output=True,text=True)
    j=json.loads(p.stdout);sr=int(j["streams"][0]["sample_rate"]);ch=j["streams"][0]["channels"]
    raw=subprocess.run(["ffmpeg","-v","error","-i",f,"-f","f32le","-ac","1","-"],capture_output=True).stdout
    x=np.frombuffer(raw,np.float32).astype(np.float64)
    lu=subprocess.run(["ffmpeg","-hide_banner","-i",f,"-af","ebur128=peak=true","-f","null","-"],capture_output=True,text=True).stderr
    m=re.findall(r"I:\s+(-?[\d.]+|-inf) LUFS",lu); I=m[-1] if m else "nan"
    tp=re.findall(r"Peak:\s+(-?[\d.]+|-inf) dBFS",lu); TP=tp[-1] if tp else "nan"
    pk=np.max(np.abs(x)) if len(x) else 0
    clip=int(np.sum(np.abs(x)>=0.999))
    rms=20*np.log10(np.sqrt(np.mean(x**2))+1e-12)
    dc=np.mean(x)
    fq,P=welch(x,sr,nperseg=min(4096,len(x)))
    tot=P.sum()+1e-20
    b25=P[(fq>=2000)&(fq<5000)].sum()/tot; b8=P[fq>=8000].sum()/tot
    n=int(0.002*sr); s0=abs(x[0]); e0=abs(x[-1])
    st=np.max(np.abs(x[:n]))/(pk+1e-9); en=np.max(np.abs(x[-n:]))/(pk+1e-9)
    # loop seam: diff at wrap vs typical diff
    d=np.abs(np.diff(x)); seam=abs(x[0]-x[-1])/(np.percentile(d,99)+1e-9)
    rows.append(dict(f=os.path.relpath(f,root),sr=sr,ch=ch,dur=round(len(x)/sr,2),LUFS=I,TP=TP,peak=round(20*np.log10(pk+1e-12),1),clip=clip,rms=round(rms,1),dc=round(dc,4),hf25=round(b25*100,1),hf8=round(b8*100,1),start=round(st,2),end=round(en,2),seam=round(seam,2)))
import csv
w=csv.DictWriter(open(out,"w",newline=""),fieldnames=rows[0].keys());w.writeheader();w.writerows(rows)
