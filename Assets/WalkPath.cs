using UnityEngine;

// Shared camera path and motion for the 09 viewer and 10 Game camera.
internal struct WalkCamera
{
    internal Vector3 position;
    internal Quaternion rotation;
    internal float fov;
    internal const float Seconds=14f;
    internal static WalkCamera Home => Tour(0);
    internal static WalkCamera Look(Vector3 eye,Vector3 target,float degrees)
        => new WalkCamera {position=eye,rotation=Quaternion.LookRotation(target-eye),fov=degrees};

    internal static void Pose(float phase,out Vector2 light,out Vector2 sphere)
    {
        float a=2*Mathf.PI*Mathf.Repeat(phase,1);
        light=new Vector2(.42f*Mathf.Sin(a),-.02f+.37f*Mathf.Sin(2*a));
        sphere=new Vector2(.36f+.18f*Mathf.Sin(a+.35f),-.27f+.21f*Mathf.Sin(a));
    }

    internal void Bind(ComputeShader shader)
    {
        float tan=Mathf.Tan(fov*Mathf.Deg2Rad*.5f);
        shader.SetVector("Eye",position);
        shader.SetVector("Forward",rotation*Vector3.forward);
        shader.SetVector("Right",rotation*Vector3.right*tan);
        shader.SetVector("Up",rotation*Vector3.up*tan);
    }

    // Closed Catmull-Rom path. Targets and FOV vary smoothly with the eye.
    static readonly Vector4[] Eyes={
        new Vector4(0,1,-3.48f,46.5f),
        new Vector4(.57f,1.02f,-2.61f,49),
        new Vector4(.88f,1.05f,-1.62f,62),
        new Vector4(.82f,1.24f,-.79f,78),
        new Vector4(.79f,1.39f,-.08f,86),
        new Vector4(.67f,1.54f,.56f,85),
        new Vector4(.23f,1.71f,.88f,82),
        new Vector4(-.44f,1.78f,.69f,82),
        new Vector4(-.79f,1.67f,.06f,82),
        new Vector4(-.84f,1.17f,-.8f,76),
        new Vector4(-.74f,.60f,-1.67f,63),
        new Vector4(-.52f,.73f,-2.81f,48)
    };
    static readonly Vector4[] Targets={
        new Vector4(0,1,0,0), new Vector4(0,.84f,0,0), new Vector4(-.02f,.72f,.04f,0),
        new Vector4(-.04f,.62f,.04f,0), new Vector4(-.14f,.57f,.01f,0),
        new Vector4(-.2f,.56f,-.14f,0), new Vector4(-.04f,.53f,-.11f,0),
        new Vector4(.1f,.52f,-.17f,0), new Vector4(.16f,.48f,-.11f,0),
        new Vector4(.12f,.55f,.01f,0), new Vector4(.04f,.63f,.02f,0), new Vector4(0,.85f,0,0)
    };
    static Vector4 Spline(Vector4[] v,int i,float t)
    {
        int n=v.Length;
        var a=v[(i+n-1)%n]; var b=v[i]; var c=v[(i+1)%n]; var d=v[(i+2)%n];
        return b+.5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a)));
    }

    internal static WalkCamera Tour(float phase)
    {
        float f=Mathf.Repeat(phase,1)*Eyes.Length;
        int i=Mathf.FloorToInt(f);
        var eye=Spline(Eyes,i,f-i);
        return Look(eye,Spline(Targets,i,f-i),eye.w);
    }

    internal void Turn(Vector2 degrees)
    {
        var e=rotation.eulerAngles;
        float pitch=Mathf.Clamp(Mathf.DeltaAngle(0,e.x)+degrees.y,-88,88);
        rotation=Quaternion.Euler(pitch,e.y+degrees.x,0);
    }

    // Keep a small clearance from solids, also when the sphere moves into the eye.
    internal void Move(Vector3 delta,BoxStudy study,float phase)
    {
        const float gap=.032f;
        var cube=study.surfaces[5].transform;
        var sphere=study.surfaces[6].transform;
        var ext=cube.lossyScale*.5f+Vector3.one*gap;
        var inv=Quaternion.Inverse(cube.rotation);
        Pose(phase,out _,out var xz);
        var center=new Vector3(xz.x,sphere.position.y,xz.y);
        float radius=sphere.lossyScale.x*.5f+gap;
        int steps=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.025f));
        for (int i=0;i<steps;i++)
        {
            position+=delta/steps;
            for (int pass=0;pass<4;pass++)
            {
                position.x=Mathf.Clamp(position.x,-1+gap,1-gap);
                position.y=Mathf.Clamp(position.y,gap,2-gap);
                position.z=Mathf.Clamp(position.z,-4.5f,1-gap);
                var q=inv*(position-cube.position);
                var d=ext-new Vector3(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z));
                bool touched=false;
                if (Mathf.Min(d.x,Mathf.Min(d.y,d.z))>0)
                {
                    int axis=d.x<d.z ? 0:2;
                    if (q.y>0 && d.y<d[axis]) axis=1;
                    q[axis]=Mathf.Sign(q[axis])*ext[axis];
                    position=cube.position+cube.rotation*q;
                    touched=true;
                }
                var v=position-center;
                if (v.sqrMagnitude<radius*radius)
                {
                    position=center+radius*(v.sqrMagnitude>1e-10f ? v.normalized:Vector3.up);
                    touched=true;
                }
                if (!touched) break;
            }
        }
    }
}
