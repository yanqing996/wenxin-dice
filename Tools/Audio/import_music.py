import sys, pathlib, subprocess, wave, json, hashlib, shutil
sys.path.insert(0, str(pathlib.Path(__file__).parents[1] / 'AudioPython'))
import imageio_ffmpeg
root=pathlib.Path(r'D:\Unity6_Migration')
dest=root/'Assets/Resources/Audio/Music'; dest.mkdir(exist_ok=True)
tracks=[]
names={'Suno _ AI Music.m4a':'初入宗门 · 版本一','Suno _ AI Music (1).m4a':'初入宗门 · 版本二','Suno _ AI Music (2).m4a':'初入宗门 · 试听一','Suno _ AI Music (3).m4a':'初入宗门 · 试听二','Create.m4a':'国风曲 · 版本一','Create (1).m4a':'国风曲 · 版本二'}
for i,(name,title) in enumerate(names.items()):
    source=root/'SourceAssets/Audio'/name
    target=dest/f'track_{i+1:02d}.wav'
    subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-y','-i',str(source),'-vn','-ar','44100','-ac','2','-c:a','pcm_s16le',str(target)],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    with wave.open(str(target),'rb') as w: duration=w.getnframes()/w.getframerate()
    tracks.append(dict(resource=f'Audio/Music/{target.stem}',title=title,source=name,duration=duration,sha256=hashlib.sha256(source.read_bytes()).hexdigest()))
    print(name, '->',title,round(duration,2),'seconds')
(root/'Assets/Resources/Audio/music_playlist.json').write_text(json.dumps({'tracks':tracks},ensure_ascii=False,indent=2),encoding='utf-8')
