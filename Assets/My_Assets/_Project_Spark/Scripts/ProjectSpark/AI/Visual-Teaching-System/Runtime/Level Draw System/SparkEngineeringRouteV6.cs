using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Deterministic orthogonal router. Existing routes and component boxes are obstacles.
    // Failure is represented with explicit net labels rather than fabricated geometry.
    public static class SparkEngineeringRouteV6
    {
        private const int W=65,H=49;
        private static int Cell(Vector2 p)=>Mathf.Clamp(Mathf.RoundToInt(p.x*(W-1)),0,W-1)+W*Mathf.Clamp(Mathf.RoundToInt(p.y*(H-1)),0,H-1);
        private static Vector2 Point(int p)=>new Vector2((p%W)/(float)(W-1),(p/W)/(float)(H-1));
        internal static Vector2[] Find(Vector2 a,Vector2 b,List<Rect> boxes,HashSet<int> reserved)
        {
            int first=Cell(a),last=Cell(b);if(first==last)return null;
            var parent=new int[W*H];for(int i=0;i<parent.Length;i++)parent[i]=-1;
            var queue=new Queue<int>();parent[first]=first;queue.Enqueue(first);
            int[] dx={1,-1,0,0},dy={0,0,1,-1};
            while(queue.Count>0&&parent[last]<0)
            {
                int c=queue.Dequeue(),x=c%W,y=c/W;
                for(int d=0;d<4;d++)
                {
                    int nx=x+dx[d],ny=y+dy[d];if(nx<2||nx>=W-2||ny<2||ny>=H-2)continue;
                    int next=nx+ny*W;if(parent[next]>=0)continue;
                    if(next!=last&&reserved.Contains(next))continue;
                    var p=Point(next);bool blocked=false;
                    if(next!=last)foreach(var box in boxes)if(box.Contains(p)){blocked=true;break;}
                    if(blocked)continue;
                    parent[next]=c;queue.Enqueue(next);
                }
            }
            if(parent[last]<0)return null;
            var cells=new List<int>();for(int c=last;;c=parent[c]){cells.Add(c);if(c==first)break;}cells.Reverse();
            var result=new List<Vector2>{a,new Vector2(a.x,Point(first).y),Point(first)};
            for(int i=1;i<cells.Count-1;i++)
            {
                if(cells[i]-cells[i-1]!=cells[i+1]-cells[i])result.Add(Point(cells[i]));

            }
            result.Add(Point(last));result.Add(new Vector2(b.x,Point(last).y));result.Add(b);
            if(result.Count>64)return null;
            for(int i=1;i<cells.Count-1;i++)reserved.Add(cells[i]);
            return result.ToArray();
        }
        public static string SelfTest()
        {
            var obstacles=new List<Rect>{new Rect(.40f,.35f,.2f,.3f)};
            var reserved=new HashSet<int>();
            var route=Find(new Vector2(.15f,.5f),new Vector2(.85f,.5f),obstacles,reserved);
            if(route==null||route.Length<4||reserved.Count==0)return "FAIL obstacle routing";
            foreach(var point in route)if(obstacles[0].Contains(point))return "FAIL obstacle intersection";
            for(int i=1;i<route.Length;i++)
                if(Mathf.Abs(route[i].x-route[i-1].x)>.00001f&&Mathf.Abs(route[i].y-route[i-1].y)>.00001f)return "FAIL nonorthogonal segment";
            obstacles.Clear();obstacles.Add(new Rect(.44f,0,.12f,1f));
            if(Find(new Vector2(.15f,.5f),new Vector2(.85f,.5f),obstacles,new HashSet<int>())!=null)return "FAIL blocked route should fall back";
            return "PASS orthogonal routing, obstacle avoidance and blocked-route fallback";
        }
    }
}
