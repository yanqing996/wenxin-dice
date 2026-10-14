using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace WenxinMirror.UI
{
    [Serializable] public sealed class PortraitAnchor { public string name; public float x,y,angle,width; public Vector2 Point { get { return new Vector2(x,y); } } }
    [Serializable] public sealed class PortraitRegion { public string name; public float x,y,w,h; }
    [Serializable] public sealed class PortraitContour { public string name,kind; public Vector2[] points; }
    [Serializable] public sealed class PortraitInterfacePart
    { public string id,template,parent,socket,skinOwner; public PortraitAnchor plug; public PortraitAnchor[] sockets; public PortraitRegion bounds; public PortraitRegion[] regions; public PortraitContour[] contours; }
    [Serializable] public sealed class PortraitInterfaceCatalog
    { public int version; public string template,measurementStatus; public float width,height,positionTolerance,widthTolerance; public PortraitInterfacePart[] parts; }
    public struct PortraitPose
    {
        public Vector2 translation; public float angle;
        public Vector2 InverseMap(Vector2 p) { float a=-angle*Mathf.Deg2Rad;p-=translation;return new Vector2(Mathf.Cos(a)*p.x-Mathf.Sin(a)*p.y,Mathf.Sin(a)*p.x+Mathf.Cos(a)*p.y); }
        public Vector2 Map(Vector2 p) { float a=angle*Mathf.Deg2Rad;return new Vector2(Mathf.Cos(a)*p.x-Mathf.Sin(a)*p.y,Mathf.Sin(a)*p.x+Mathf.Cos(a)*p.y)+translation; }
    }
    public static class PortraitInterfaces
    {
        private static PortraitInterfaceCatalog _catalog;
        public static PortraitInterfaceCatalog Catalog { get { if(_catalog==null)_catalog=JsonUtility.FromJson<PortraitInterfaceCatalog>(Resources.Load<TextAsset>("Art/Appearance/Portrait/portrait_interfaces").text);return _catalog; } }
        public static void Reload() { _catalog=null; }
        public static string AuditCatalog(PortraitInterfaceCatalog candidate) { var old=_catalog;try{_catalog=candidate;return Audit();}finally{_catalog=old;} }
        public static PortraitInterfacePart Part(string id)
        { foreach(var p in Catalog.parts)if(p.id==id)return p;throw new InvalidOperationException("缺少立绘接口: "+id); }
        private static PortraitAnchor Socket(PortraitInterfacePart p,string name)
        { foreach(var a in p.sockets)if(a.name==name)return a;throw new InvalidOperationException(p.id+"缺少连接槽: "+name); }
        public static PortraitPose Align(PortraitInterfacePart child,PortraitInterfacePart parent,PortraitPose parentPose)
        {
            if(child.template!=parent.template)throw new InvalidOperationException(child.id+"与"+parent.id+"模板不兼容");
            var socket=Socket(parent,child.socket);
            if(child.plug.width>0 && Mathf.Abs(child.plug.width-socket.width)>Catalog.widthTolerance)throw new InvalidOperationException(child.id+"连接宽度不兼容");
            float angle=parentPose.angle+socket.angle-child.plug.angle;
            var pose=new PortraitPose{angle=angle};pose.translation=parentPose.Map(socket.Point)-pose.Map(child.plug.Point);return pose;
        }
        public static Dictionary<string,PortraitPose> Solve(int face,int eyes,int brows,int mouth,int hair,int body)
        {
            var ids=new[]{"body"+body,"neckBase","face"+face,"faceHead"+face,"hairBack"+hair,"brows"+brows,"eyes"+eyes,"nose","mouth"+mouth,"hairFront"+hair};
            var poses=new Dictionary<string,PortraitPose>();
            foreach(var id in ids)
            {
                var p=Part(id);
                if(p.template!=Catalog.template)throw new InvalidOperationException(id+"模板与母版不兼容");
                if(string.IsNullOrEmpty(p.parent)){poses.Add(id,new PortraitPose());continue;}
                string parentId=p.parent=="body"?"body"+body:"face"+face;
                var parent=Part(parentId);var pose=Align(p,parent,poses[parentId]);poses.Add(id,pose);
                foreach(var area in parent.regions)
                {
                    if(area.name!=p.socket)continue;
                    var b=p.bounds;foreach(var corner in new[]{new Vector2(b.x,b.y),new Vector2(b.x+b.w,b.y),new Vector2(b.x,b.y+b.h),new Vector2(b.x+b.w,b.y+b.h)})
                    {
                        // Feature bounds and usable regions are measured in the parent's template.
                        var local=poses[parentId].InverseMap(pose.Map(corner));
                        if(local.x<area.x || local.x>area.x+area.w || local.y<area.y || local.y>area.y+area.h)throw new InvalidOperationException(id+"超出"+parentId+"的"+area.name+"可用区域");
                    }
                }
            }
            return poses;
        }
        private static int Count(string prefix) { int n=0;while(true){bool found=false;foreach(var p in Catalog.parts)if(p.id==prefix+n){found=true;break;}if(!found)return n;n++;} }
        public static string Audit()
        {
            int n=0;for(int f=0;f<Count("face");f++)for(int e=0;e<Count("eyes");e++)for(int b=0;b<Count("brows");b++)for(int m=0;m<Count("mouth");m++)for(int h=0;h<Count("hairFront");h++)for(int c=0;c<Count("body");c++)
            {
                var poses=Solve(f,e,b,m,h,c);foreach(var kv in poses)
                {
                    var p=Part(kv.Key);if(string.IsNullOrEmpty(p.parent))continue;
                    string pid=p.parent=="body"?"body"+c:"face"+f;var target=poses[pid].Map(Socket(Part(pid),p.socket).Point);
                    if(Vector2.Distance(kv.Value.Map(p.plug.Point),target)>Catalog.positionTolerance)throw new Exception("接口未对齐: "+kv.Key);
                }n++;
            }
            var sample=Part("face0");var original=sample.plug.x;sample.plug.x+=17;
            try { var poses=Solve(0,0,0,0,0,0);if(Vector2.Distance(poses["face0"].Map(sample.plug.Point),Part("body0").sockets[0].Point)>.01f)throw new Exception("源接口偏移未被对齐"); }finally{sample.plug.x=original;}
            var sourceAngle=sample.plug.angle;sample.plug.angle=12;
            try{var poses=Solve(0,0,0,0,0,0);if(Mathf.Abs(poses["face0"].angle+12)>.01f)throw new Exception("方向未对齐");}finally{sample.plug.angle=sourceAngle;}
            var width=sample.plug.width;sample.plug.width+=100;bool rejected=false;try{Solve(0,0,0,0,0,0);}catch(InvalidOperationException){rejected=true;}finally{sample.plug.width=width;}if(!rejected)throw new Exception("未检出宽度不兼容");
            var template=sample.template;sample.template="incompatible";rejected=false;try{Solve(0,0,0,0,0,0);}catch(InvalidOperationException){rejected=true;}finally{sample.template=template;}if(!rejected)throw new Exception("未检出模板不兼容");
            var missing=sample.socket;sample.socket="missing";rejected=false;try{Solve(0,0,0,0,0,0);}catch(InvalidOperationException){rejected=true;}finally{sample.socket=missing;}if(!rejected)throw new Exception("未检出缺失连接槽");
            var eye=Part("eyes0");var eyeX=eye.bounds.x;eye.bounds.x+=300;rejected=false;try{Solve(0,0,0,0,0,0);}catch(InvalidOperationException){rejected=true;}finally{eye.bounds.x=eyeX;}if(!rejected)throw new Exception("未检出五官区域越界");
            return "PASS: "+n+" combinations, mating anchors, feature regions, shifted source plug, direction, width/template/missing socket/outside region rejection. Visual approval is separate.";
        }
    }
    public sealed class PortraitInterfaceOverlay : MaskableGraphic
    {
        public string[] Ids;public Dictionary<string,PortraitPose> Poses;
        private void Line(VertexHelper vh,Vector2 a,Vector2 b,Color32 c)
        {
            Vector2 d=(b-a).normalized;Vector2 normal=new Vector2(-d.y,d.x)*1.5f;int i=vh.currentVertCount;
            vh.AddVert(a-normal,c,Vector2.zero);vh.AddVert(a+normal,c,Vector2.zero);vh.AddVert(b+normal,c,Vector2.zero);vh.AddVert(b-normal,c,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
        }
        private Vector2 Screen(Vector2 p) { return new Vector2(p.x-512,768-p.y); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(Ids==null)return;
            foreach(var id in Ids)
            {
                var part=PortraitInterfaces.Part(id);var pose=Poses[id];Color32 color=id.StartsWith("body")?new Color32(255,180,70,255):new Color32(80,240,180,255);
                var point=Screen(pose.Map(part.plug.Point));Line(vh,point-Vector2.right*9,point+Vector2.right*9,color);Line(vh,point-Vector2.up*9,point+Vector2.up*9,color);
                if(part.contours!=null)foreach(var contour in part.contours)
                { for(int i=0;i<contour.points.Length;i++)Line(vh,Screen(pose.Map(contour.points[i])),Screen(pose.Map(contour.points[(i+1)%contour.points.Length])),color); }
                foreach(var region in part.regions)
                {
                    var a=Screen(pose.Map(new Vector2(region.x,region.y)));var b=Screen(pose.Map(new Vector2(region.x+region.w,region.y)));var c=Screen(pose.Map(new Vector2(region.x+region.w,region.y+region.h)));var d=Screen(pose.Map(new Vector2(region.x,region.y+region.h)));
                    Line(vh,a,b,color);Line(vh,b,c,color);Line(vh,c,d,color);Line(vh,d,a,color);
                }
                foreach(var socket in part.sockets)
                {
                    if(socket.width<=0)continue;var a=Screen(pose.Map(socket.Point-new Vector2(socket.width/2,0)));var b=Screen(pose.Map(socket.Point+new Vector2(socket.width/2,0)));Line(vh,a,b,new Color32(255,180,70,255));
                }
            }
        }
    }
}

