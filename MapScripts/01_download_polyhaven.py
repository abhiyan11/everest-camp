"""Download the CC0 Poly Haven assets used by the map. Verifies md5; refuses to pass the size cap."""
import json,os,sys,hashlib,urllib.request
from concurrent.futures import ThreadPoolExecutor
OUT=sys.argv[1]; CAP=1.45e9; UA={'User-Agent':'generic-client'}
MODELS={'fir_tree_01':'1k','fir_sapling':'1k','boulder_01':'2k','namaqualand_boulder_05':'2k','rock_moss_set_01':'2k','rock_moss_set_02':'2k',
'namaqualand_cliff_02':'2k','mountainside':'2k','rock_face_01':'2k','rock_07':'2k','grass_medium_01':'2k','fern_02':'2k','flower_ursinia':'2k',
'flower_heliophila':'2k','dandelion_01':'2k','shrub_02':'2k','shrub_04':'2k','tree_stump_01':'2k','dead_tree_trunk_02':'2k'}
TERRAIN=['snow_02','rock_face_03','gray_rocks','leafy_grass','withered_grass','forest_ground_04','forest_leaves_02','ganges_river_pebbles','rocky_trail']
VILLAGE=['stacked_stone_wall','stone_wall_04','white_rough_plaster','roof_slates_03','rusty_corrugated_iron','dark_wooden_planks','weathered_planks','blue_painted_planks','pine_bark','stony_dirt_path']
HDRI={'kloofendal_48d_partly_cloudy_puresky':'4k','table_mountain_2_puresky':'2k'}
def api(i): return json.load(urllib.request.urlopen(urllib.request.Request(f'https://api.polyhaven.com/files/{i}',headers=UA)))
jobs=[]
def add(p,e): jobs.append((os.path.join(OUT,p),e['url'],e['size'],e['md5']))
for m,q in MODELS.items():
    e=api(m)['blend'][q]['blend']; add(f'models/{m}/{m}.blend',e)
    for k,v in e.get('include',{}).items():
        k=os.path.normpath(k); assert not k.startswith('..') and not os.path.isabs(k); add(f'models/{m}/{k}',v)
for lst,q in((TERRAIN,'4k'),(VILLAGE,'2k')):
    for t in lst:
        d=api(t)
        for s in('Diffuse','nor_gl','arm','Displacement'):
            if s in d: add(f'textures/{t}/{t}_{s}.jpg',d[s][q]['jpg'])
            else: print('missing',t,s)
for h,q in HDRI.items(): add(f'hdri/{h}.hdr',api(h)['hdri'][q]['hdr'])
tot=sum(j[2] for j in jobs); print(len(jobs),'files',round(tot/1e6),'MB'); assert tot<CAP
def get(j):
    p,u,s,m=j; os.makedirs(os.path.dirname(p),exist_ok=True)
    for _ in range(3):
        if os.path.exists(p) and os.path.getsize(p)==s and hashlib.md5(open(p,'rb').read()).hexdigest()==m: return None
        try: open(p,'wb').write(urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=120).read())
        except Exception as e: err=e
    return p
bad=[x for x in ThreadPoolExecutor(6).map(get,jobs) if x]; print('failed:',bad)
