using System;
using UnityEngine;

namespace CivicPressure
{
    // The rioters' answer to an armed-support call: piled up in front of a police line, sturdier the longer they are left to it.
    internal sealed class DevBarricade
    {
        internal const int Crew=6;
        internal const float BuildTime=50, Gap=4.5f, Reach=2.4f, Contact=1.6f;
        internal bool Placed, Broken;
        internal int Side; // +1 when the crowd stands further along the route
        internal float Station, Strength;
        internal Vector3 Center;
        internal Vector3[] Route;
        internal DevBarricadeModel Model;
        internal bool Standing { get { return Placed && !Broken && Strength>0; } }
        internal bool Shelters { get { return Standing && Strength>=.5f; } }
        internal void Build(int hands,float delta)
        { Strength=Math.Min(1,Strength+Math.Max(0,delta)*Math.Min(Crew,hands)/(Crew*BuildTime)); }
        // Even one officer clears it faster than a full crew repairs it, so it can delay the police but never stop them.
        internal void TearDown(int officers,float delta)
        {
            Strength-=Math.Max(0,delta)*Math.Max(3,Math.Min(12,officers))/96f;
            if(Strength<=0) { Strength=0; Broken=true; }
        }
        internal bool Within(float line) { return Standing && (Station-line)*Side<=Reach; }
        internal bool Between(float a,float b) { return Standing && (a-Station)*(b-Station)<0; }
        // Each carrier goes back for material, brings it up, then sets it down.
        internal static bool Fetching(float clock,int slot) { return (clock+slot*1.3f)%6<2.2f; }
    }
    public sealed partial class CrowdPreview
    {
        private void DevPlaceBarricade(DevRoadRibbon road,int side,float limit)
        {
            DevPoliceLineState line=devLines[side], other=devLines[1-side]; DevBarricade wall=line.Wall;
            if(wall.Placed || devBackup==null || (other.Ready && other.Active && Math.Abs(other.Station-line.Station)<14)) return;
            int crowd=side==0 ? 1 : -1; float station=line.Station+crowd*DevBarricade.Gap;
            if(station<1 || station>limit-1) return;
            Vector3 forward;
            wall.Placed=true; wall.Side=crowd; wall.Station=station; wall.Route=road.Points; wall.Center=road.At(station,0,out forward);
        }
        private void DevBarricadeTick(DevRoadRibbon road,int side,float limit,float delta,bool planning)
        {
            DevPoliceLineState line=devLines[side]; DevBarricade wall=line.Wall;
            if(!wall.Placed || wall.Broken) return;
            if(wall.Route!=road.Points) { float lateral; road.Project(wall.Center,out wall.Station,out lateral); wall.Route=road.Points; }
            if(wall.Station>limit) { wall.Broken=true; return; } // the road under it is gone
            if(wall.Within(line.Station)) {
                int officers=0;
                foreach(DevCombatant officer in devPolice) if(officer!=null && officer.Line==side && !officer.Gone && officer.Prisoner<0 && officer.Hits<officer.Limit) officers++;
                if(officers>0) wall.TearDown(officers,delta);
            }
            int hands=0;
            for(int i=0;i<devRioters.Length;i++) {
                DevCombatant person=devRioters[i];
                if(planning && !wall.Broken && wall.Strength<1 && hands<DevBarricade.Crew && !DevPoliceLineRules.Melee(i) && DevBuilder(person,i,side)) person.BuildSlot=hands;
                if(person!=null && person.BuildSlot>=0 && DevBuilder(person,i,side)) hands++;
            }
            if(!wall.Broken) wall.Build(hands,delta);
        }
        private bool DevBuilder(DevCombatant person,int index,int side)
        {
            return person!=null && !person.Dead && !person.Gone && !person.Fleeing && !person.Detained && person.Weapon==null && person.Pickup==null && !devRiotBorrowed[index] &&
                !DevCombatRules.Down(devBattleClock,person.DownUntil) && person.Target>=0 && person.Target<devPolice.Length && devPolice[person.Target]!=null && devPolice[person.Target].Line==side;
        }
        private void DevCarryMaterial(DevCombatant person,DevBarricade wall,DevRoadRibbon road,float width,float delta)
        {
            Vector3 forward; road.At(wall.Station,0,out forward);
            DevMoveSlot(person,road,wall.Station+wall.Side*(DevBarricade.Fetching(devBattleClock,person.BuildSlot) ? 6 : 1.1f),
                ((person.BuildSlot+.5f)/DevBarricade.Crew*2-1)*width,delta*2.6f);
            person.Aim=person.Position-forward*wall.Side;
        }
        // Every other officer in the front row swings at the pile instead of shooting over it.
        private bool DevBatterBarricade(DevCombatant officer,int index)
        {
            DevPoliceLineState line=devLines[officer.Line];
            if(officer.Armed || index%2!=0 || !line.Wall.Within(line.Station) || DevPoliceLineRules.SlotBack(officer.LineSlot,line.Width)>0) return false;
            officer.Action=1; officer.ActionAt=devBattleClock; officer.NextAttack=devBattleClock+1.8f+index%3*.2f;
            DevPoliceSound(officer.Position,false,false);
            return true;
        }
        // Rounds from the police side partly hit the pile instead of the people behind it.
        private float DevCover(DevCombatant officer,DevCombatant rioter,DevRoadRibbon road)
        {
            float cover=0;
            foreach(DevPoliceLineState line in devLines) if(line.Wall.Standing) {
                DevLocate(officer,road); DevLocate(rioter,road);
                if(line.Wall.Between(officer.Station,rioter.Station)) cover=Math.Max(cover,line.Wall.Strength*.5f);
            }
            return cover;
        }
        // People cross over the pile, never through it.
        private float DevClimb(DevCombatant person,DevRoadRibbon road)
        {
            float height=0;
            if(road!=null && person.MotionRoute==road.Points) foreach(DevPoliceLineState line in devLines) if(line.Wall.Placed) {
                float near=1-Math.Abs(person.Station-line.Wall.Station)/1.1f;
                if(near>0) height=Math.Max(height,(line.Wall.Broken ? .1f : line.Wall.Strength*1.05f)*Mathf.SmoothStep(0,1,Math.Min(1,near*1.6f)));
            }
            return height;
        }
        private void DevShowBarricades(DevRoadRibbon road,float delta)
        {
            if(road==null) return;
            foreach(DevPoliceLineState line in devLines) {
                DevBarricade wall=line.Wall; if(!wall.Placed) continue;
                if(wall.Model==null) {
                    Shader shader=Shader.Find("Diffuse"); if(shader==null) continue;
                    Vector3 forward, center=road.At(wall.Station,0,out forward);
                    float width=(road.At(wall.Station,100,out forward)-center).magnitude;
                    wall.Model=new DevBarricadeModel(transform,wall.Center,Quaternion.LookRotation(forward*-wall.Side),width,shader,wall.Side+2);
                }
                wall.Model.Show(wall.Broken ? 0 : wall.Strength,delta);
            }
        }
        private static void DevClearBarricade(DevPoliceLineState line)
        { if(line.Wall.Model!=null) line.Wall.Model.Dispose(); line.Wall=new DevBarricade(); }
        private string DevBarricadeStatus()
        {
            string text="";
            foreach(DevPoliceLineState line in devLines) if(line.Wall.Placed) text+=(text.Length==0 ? " · 바리케이드 " : "/")+(line.Wall.Broken ? "붕괴" : (int)(line.Wall.Strength*100)+"%");
            return text;
        }
    }
    // One mesh and one material per barricade, so a hundred pieces cost a single draw. Forward is the police side.
    internal sealed class DevBarricadeModel
    {
        private struct Piece
        {
            internal Vector3 Size, Place, Lying;
            internal Quaternion Turn, LyingTurn;
            internal bool Round, Seen, Fell;
            internal int First;
            internal float Need, Shown;
        }
        private const int Tiles=4, Tile=32, Sides=10;
        private readonly GameObject root;
        private readonly Mesh mesh=new Mesh();
        private readonly Material material;
        private readonly Texture2D paint;
        private readonly Piece[] pieces;
        private readonly Vector3[] points, normals;
        private readonly Vector3[] box=new Vector3[24], boxNormals=new Vector3[24], drum=new Vector3[Sides*4], drumNormals=new Vector3[Sides*4];
        internal DevBarricadeModel(Transform parent,Vector3 center,Quaternion facing,float width,Shader shader,int seed)
        {
            System.Random random=new System.Random(seed);
            int columns=Math.Max(2,Math.Min(14,(int)Math.Round(width*2/2.1f))); float spacing=width*2/columns;
            pieces=new Piece[columns*7]; int[] tiles=new int[pieces.Length];
            int[] order=new int[columns]; for(int i=0;i<columns;i++) order[i]=i;
            int made=0;
            // Tyres and crates first, then planks and a second course, then metal sheets and stakes toward the police.
            for(int layer=0;layer<7;layer++) {
                for(int i=columns-1;i>0;i--) { int swap=random.Next(i+1), kept=order[i]; order[i]=order[swap]; order[swap]=kept; }
                foreach(int column in order) {
                    float x=(column+.5f)*spacing-width, a=(float)random.NextDouble()-.5f, b=(float)random.NextDouble()-.5f; bool tyres=column%2==0;
                    Piece piece=new Piece(); int tile=0;
                    if(layer<2 && tyres) { piece.Round=true; tile=2; piece.Size=new Vector3(.88f,.27f,.88f); piece.Place=new Vector3(x-.45f+a*.12f,.135f+layer*.27f,b*.2f); piece.Turn=Quaternion.Euler(a*8,0,b*8); }
                    else if(layer==0) { tile=1; piece.Size=new Vector3(.95f,.62f,.7f); piece.Place=new Vector3(x-.4f,.31f,b*.25f); piece.Turn=Quaternion.Euler(0,a*36,0); }
                    else if(layer==1) { piece.Size=new Vector3(.8f,.5f,.62f); piece.Place=new Vector3(x-.35f+a*.2f,.87f,b*.2f); piece.Turn=Quaternion.Euler(0,20+a*50,b*8); }
                    else if(layer==2) { tile=tyres ? 1 : 2; piece.Round=!tyres; piece.Size=tyres ? new Vector3(.9f,.66f,.66f) : new Vector3(.88f,.27f,.88f); piece.Place=new Vector3(x+.5f,tyres ? .33f : .135f,b*.3f); piece.Turn=Quaternion.Euler(0,a*40,0); }
                    else if(layer==3) { piece.Size=new Vector3(spacing*1.35f,.2f,.07f); piece.Place=new Vector3(x+a*.4f,.62f+b*.2f,.5f); piece.Turn=Quaternion.Euler(-12,a*10,b*22); }
                    else if(layer==4) { piece.Round=!tyres; tile=tyres ? 0 : 2; piece.Size=tyres ? new Vector3(.75f,.45f,.6f) : new Vector3(.84f,.27f,.84f); piece.Place=new Vector3(x+.35f,tyres ? .9f : .42f,b*.2f); piece.Turn=Quaternion.Euler(a*10,a*60,b*8); }
                    else if(layer==5) { tile=3; piece.Size=new Vector3(1.35f,1.15f,.05f); piece.Place=new Vector3(x+a*.5f,.62f,.68f); piece.Turn=Quaternion.Euler(-16+b*6,a*16,b*10); }
                    else { tile=column%3==0 ? 1 : 0; piece.Size=new Vector3(.13f,.1f,2f); piece.Place=new Vector3(x+a*.9f,.88f,.45f+b*.2f); piece.Turn=Quaternion.Euler(-34+a*12,b*40,0); }
                    // Where it ends up once the police have pulled it down.
                    float thick=piece.Round ? piece.Size.y : Math.Min(piece.Size.x,Math.Min(piece.Size.y,piece.Size.z));
                    piece.Lying=new Vector3(x+a*2,thick*.5f+.01f,(random.Next(2)==0 ? -1 : 1)*(.5f+(float)random.NextDouble()*1.5f));
                    piece.LyingTurn=Quaternion.Euler(!piece.Round && thick==piece.Size.z ? 90 : 0,(float)random.NextDouble()*360,0);
                    piece.Need=(made+.5f)/pieces.Length;
                    tiles[made]=tile; pieces[made++]=piece;
                }
            }
            Shapes();
            int total=0, corners=0;
            for(int i=0;i<pieces.Length;i++) { pieces[i].First=total; total+=pieces[i].Round ? drum.Length : box.Length; corners+=pieces[i].Round ? Sides*12-12 : 36; }
            points=new Vector3[total]; normals=new Vector3[total]; Vector2[] uv=new Vector2[total]; int[] triangles=new int[corners]; int at=0;
            for(int i=0;i<total;i++) normals[i]=Vector3.up;
            for(int i=0;i<pieces.Length;i++) {
                int first=pieces[i].First, count=pieces[i].Round ? drum.Length : box.Length;
                for(int k=0;k<count;k++) uv[first+k]=new Vector2((tiles[i]+(k%4==1 || k%4==2 ? .94f : .06f))/Tiles,k%4>1 ? .94f : .06f);
                if(!pieces[i].Round) for(int face=0;face<6;face++) at=Quad(triangles,at,first+face*4);
                else {
                    for(int s=0;s<Sides;s++) {
                        int next=(s+1)%Sides;
                        triangles[at++]=first+s; triangles[at++]=first+Sides+s; triangles[at++]=first+Sides+next;
                        triangles[at++]=first+s; triangles[at++]=first+Sides+next; triangles[at++]=first+next;
                    }
                    for(int s=1;s<Sides-1;s++) {
                        triangles[at++]=first+Sides*2; triangles[at++]=first+Sides*2+s; triangles[at++]=first+Sides*2+s+1;
                        triangles[at++]=first+Sides*3; triangles[at++]=first+Sides*3+s+1; triangles[at++]=first+Sides*3+s;
                    }
                }
            }
            mesh.vertices=points; mesh.normals=normals; mesh.uv=uv; mesh.triangles=triangles;
            mesh.bounds=new Bounds(Vector3.up,new Vector3(width*2+4,4,8));
            paint=new Texture2D(Tile*Tiles,Tile,TextureFormat.ARGB32,false); paint.wrapMode=TextureWrapMode.Clamp;
            Color[] colors=new Color[Tile*Tiles*Tile];
            for(int y=0;y<Tile;y++) for(int x=0;x<Tile*Tiles;x++) colors[y*Tile*Tiles+x]=Grain(x/Tile,x%Tile,y,(float)random.NextDouble());
            paint.SetPixels(colors); paint.Apply();
            material=new Material(shader); material.mainTexture=paint;
            root=new GameObject("CivicPressure_Barricade"); root.transform.parent=parent; root.transform.position=center; root.transform.rotation=facing;
            root.AddComponent<MeshFilter>().sharedMesh=mesh; root.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        private static int Quad(int[] triangles,int at,int first)
        {
            triangles[at++]=first; triangles[at++]=first+2; triangles[at++]=first+3;
            triangles[at++]=first; triangles[at++]=first+1; triangles[at++]=first+2;
            return at;
        }
        // Light wood, dark wood, rubber, ribbed metal.
        private static Color Grain(int tile,int x,int y,float noise)
        {
            float shade=1-.12f*noise;
            if(tile==3) { shade*=x%8<2 ? .72f : 1; if(noise>.93f) return new Color(.42f,.27f,.18f); return new Color(.47f*shade,.52f*shade,.55f*shade); }
            if(tile==2) { shade*=y%8<2 ? 1.5f : 1; return new Color(.085f*shade,.085f*shade,.09f*shade); }
            shade*=y%11==0 ? .55f : y%4==0 ? .9f : 1;
            return tile==0 ? new Color(.58f*shade,.43f*shade,.26f*shade) : new Color(.36f*shade,.25f*shade,.15f*shade);
        }
        private void Shapes()
        {
            Vector3[] outward={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            for(int face=0;face<6;face++) {
                Vector3 n=outward[face], u=face<2 ? Vector3.forward : Vector3.right, v=Vector3.Cross(n,u);
                for(int k=0;k<4;k++) {
                    box[face*4+k]=(n+u*(k==1 || k==2 ? 1 : -1)+v*(k>1 ? 1 : -1))*.5f; boxNormals[face*4+k]=n;
                }
            }
            for(int s=0;s<Sides;s++) {
                double angle=s*Math.PI*2/Sides; Vector3 rim=new Vector3((float)Math.Cos(angle),0,(float)Math.Sin(angle));
                drum[s]=rim*.5f+Vector3.down*.5f; drum[Sides+s]=rim*.5f+Vector3.up*.5f; drumNormals[s]=drumNormals[Sides+s]=rim;
                drum[Sides*2+s]=drum[s]; drumNormals[Sides*2+s]=Vector3.down; drum[Sides*3+s]=drum[Sides+s]; drumNormals[Sides*3+s]=Vector3.up;
            }
        }
        // Pieces are handed up from the crowd side and tumble onto the road when they are pulled down.
        internal void Show(float strength,float delta)
        {
            bool changed=false;
            for(int i=0;i<pieces.Length;i++) {
                Piece piece=pieces[i]; bool up=strength>=piece.Need; float goal=up ? 1 : 0;
                if(up) piece.Seen=true;
                if(!piece.Seen || piece.Shown==goal || delta<=0) continue;
                piece.Shown=Mathf.MoveTowards(piece.Shown,goal,delta/.45f);
                if(!up) piece.Fell=true; else if(piece.Shown==1) piece.Fell=false;
                float t=Mathf.SmoothStep(0,1,piece.Shown);
                Vector3 place=Vector3.Lerp(piece.Fell ? piece.Lying : piece.Place+new Vector3(0,.55f,-.9f),piece.Place,t);
                if(piece.Fell) place.y+=(float)Math.Sin(piece.Shown*Math.PI)*.25f;
                Quaternion turn=piece.Fell ? Quaternion.Slerp(piece.LyingTurn,piece.Turn,t) : piece.Turn;
                Vector3[] shape=piece.Round ? drum : box, directions=piece.Round ? drumNormals : boxNormals;
                for(int k=0;k<shape.Length;k++) {
                    points[piece.First+k]=place+turn*new Vector3(shape[k].x*piece.Size.x,shape[k].y*piece.Size.y,shape[k].z*piece.Size.z);
                    normals[piece.First+k]=turn*directions[k];
                }
                pieces[i]=piece; changed=true;
            }
            if(changed) { mesh.vertices=points; mesh.normals=normals; }
        }
        internal void Dispose()
        {
            if(root!=null) UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(mesh); UnityEngine.Object.Destroy(material); UnityEngine.Object.Destroy(paint);
        }
    }
}
