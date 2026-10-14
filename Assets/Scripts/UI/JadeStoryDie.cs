using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace WenxinMirror.UI
{
    // An actual twenty-faced jade die drawn into the existing uGUI canvas.
    // Animation is cosmetic; no game RNG is used by this view.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JadeStoryDie : MaskableGraphic
    {
        public Quaternion Pose=Quaternion.Euler(12,18,9);
        static readonly Vector3[] Points=CreatePoints();
        static readonly List<int[]> Faces=CreateFaces();
        static Vector3[] CreatePoints()
        {
            float t=(1+Mathf.Sqrt(5))/2;
            var p=new[]{new Vector3(-1,t,0),new Vector3(1,t,0),new Vector3(-1,-t,0),new Vector3(1,-t,0),
                new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
                new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1)};
            for(int i=0;i<p.Length;i++)p[i]=p[i].normalized;
            return p;
        }
        static List<int[]> CreateFaces()
        {
            var f=new List<int[]>();float edge=(Points[0]-Points[1]).sqrMagnitude;
            for(int a=0;a<12;a++)for(int b=a+1;b<12;b++)for(int c=b+1;c<12;c++)
                if(Mathf.Abs((Points[a]-Points[b]).sqrMagnitude-edge)<.01f &&
                   Mathf.Abs((Points[a]-Points[c]).sqrMagnitude-edge)<.01f &&
                   Mathf.Abs((Points[b]-Points[c]).sqrMagnitude-edge)<.01f)f.Add(new[]{a,b,c});
            return f;
        }
        public void Turn(Quaternion pose){Pose=pose;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();float radius=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.44f;
            var rotated=new Vector3[12];for(int i=0;i<12;i++)rotated[i]=Pose*Points[i];
            var order=new List<int[]>(Faces);order.Sort((a,b)=>
                (rotated[a[0]].z+rotated[a[1]].z+rotated[a[2]].z).CompareTo(rotated[b[0]].z+rotated[b[1]].z+rotated[b[2]].z));
            foreach(var f in order)
            {
                var a=rotated[f[0]];var b=rotated[f[1]];var c=rotated[f[2]];
                Vector2 pa=new Vector2(a.x,a.y)*radius,pb=new Vector2(b.x,b.y)*radius,pc=new Vector2(c.x,c.y)*radius;
                float light=Mathf.Clamp01(.48f+(a.z+b.z+c.z)*.18f+(a.y+b.y+c.y)*.1f);
                var jade=Color.Lerp(new Color(.025f,.12f,.14f),new Color(.24f,.57f,.48f),light);
                Tri(vh,pa,pb,pc,new Color(.76f,.64f,.39f));
                var center=(pa+pb+pc)/3;
                Tri(vh,Vector2.Lerp(pa,center,.045f),Vector2.Lerp(pb,center,.045f),Vector2.Lerp(pc,center,.045f),jade);
                // Inlaid corner ornament, kept subtle so the rolled number remains legible.
                Tri(vh,Vector2.Lerp(pa,center,.15f),Vector2.Lerp(pa,pb,.22f),Vector2.Lerp(pa,pc,.22f),new Color(.62f,.72f,.55f));
            }
        }
        static void Tri(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Color color)
        {int i=vh.currentVertCount;vh.AddVert(a,color,Vector2.zero);vh.AddVert(b,color,Vector2.zero);vh.AddVert(c,color,Vector2.zero);vh.AddTriangle(i,i+1,i+2);}
    }
}
