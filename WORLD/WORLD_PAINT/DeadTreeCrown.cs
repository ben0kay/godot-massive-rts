// Builds reusable bare branch silhouettes in the same crown coordinate space as pines.
using Godot;

namespace MassiveRts;

internal static class DeadTreeCrown
{
    internal static Mesh Build(Material material, bool alternate, int lod)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        int sides = lod == 0 ? 6 : 3;
        Segment(new Vector3(0,-.55f,0), new Vector3(alternate ? .10f : -.06f, alternate ? .58f : .83f,0), .105f, .022f);
        int branches = lod == 0 ? (alternate ? 5 : 6) : lod == 1 ? 4 : 2;
        for (int i = 0; i < branches; i++)
        {
            float angle = i * 2.39996f + (alternate ? .9f : 0f);
            var direction = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            float y = -.29f + i * .13f;
            var start = new Vector3(0,y,0);
            var joint = start + direction * (alternate ? .28f : .22f) + Vector3.Up * .14f;
            var tip = joint + direction * (alternate ? .24f : .16f) + Vector3.Up * (alternate ? .12f : .29f);
            Segment(start,joint,.056f,.036f);
            Segment(joint,tip,.036f,.009f);
            if (lod == 0 && i % 2 == 0)
                Segment(joint,joint + direction.Rotated(Vector3.Up,.65f)*.17f + Vector3.Up*.22f,.026f,.006f);
        }
        return surface.Commit();

        void Segment(Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 axis = (b-a).Normalized();
            Vector3 u = axis.Cross(Mathf.Abs(axis.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized();
            Vector3 v = axis.Cross(u).Normalized();
            Vector3 Normal(int index)
            {
                float angle = index * Mathf.Tau / sides;
                return u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
            }
            void Vertex(Vector3 point, Vector3 normal)
            {
                surface.SetNormal(normal);
                surface.SetColor(Colors.White);
                surface.SetUV(new Vector2(Mathf.Max(0f,normal.Y),0));
                surface.AddVertex(point);
            }
            for(int i=0;i<sides;i++)
            {
                var n=Normal(i); var m=Normal(i+1);
                Vertex(a+n*ra,n); Vertex(b+n*rb,n); Vertex(b+m*rb,m);
                Vertex(a+n*ra,n); Vertex(b+m*rb,m); Vertex(a+m*ra,m);
            }
        }
    }
}
