using System; using System.Numerics; using AllTheCircles.Sim; using AllTheCircles.Sim.Flight;
static class NoseProbe {
  public static int Run() {
    foreach (var t in new[]{AircraftType.Base, AircraftType.RadiusJet, AircraftType.RateJet}) foreach (var v in new[]{110f,150f}) foreach (var over in new[]{false,true}) {
      var d = AircraftDefs.Get(t); var b = new FlightBody{Frame=d.Frame.Clone(),Fbw=d.Fbw.Clone()};
      b.Reset(new Vector3(0,4000,0), SimMath.Forward, v); b.Power=2f;
      // a wings-vertical pull, so gravity neither helps nor hinders the turn
      b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -MathF.PI/2));
      Vector3 n0=b.Forward, p0=b.Velocity; float e0=b.Position.Y+v*v/(2*SimMath.G); float maxA=0; float stall=-1; string o="";
      for(int i=1;i<=480;i++){ b.Input=new PilotInput{Pitch=1,Throttle=1,OverPull=over}; b.Step(); maxA=Math.Max(maxA,b.Alpha); if(b.InStall&&stall<0)stall=i/240f;
        if(i%240==0){float e=b.Position.Y+b.Speed*b.Speed/(2*SimMath.G); o+=$" | {i/240}s nose {SimMath.Angle(n0,b.Forward)*57.3f:0} path {SimMath.Angle(p0,b.Velocity)*57.3f:0} speed {b.Speed:0} energy {e-e0:0}m";}}
      Console.WriteLine($"{t} {v} m/s over={over}{o} | max alpha {maxA*57.3f:0} stall {stall:0.0}");
    }
    foreach (var t in new[]{AircraftType.RadiusJet}) { var f=AircraftDefs.Get(t).Frame; for(int d=20;d<=50;d+=2){ float a=d/57.3f; var b=new FlightBody{Frame=f,Fbw=AircraftDefs.Get(t).Fbw}; Console.Write($" {d}:{b.LiftCoefficient(a):0.00}/{b.DragCoefficient(a,0,0.4f):0.00}"); } Console.WriteLine(); }
    foreach (var v in new[]{110f,150f,200f}) { var d=AircraftDefs.RateJet; var b=new FlightBody{Frame=d.Frame,Fbw=d.Fbw}; b.Reset(new Vector3(0,4000,0),SimMath.Forward,v); b.Power=2; float t90=-1,mx=0; for(int i=1;i<=480;i++){b.Input=new PilotInput{Roll=1,Throttle=1};b.Step();mx=Math.Max(mx,b.RollRate); if(t90<0&&b.Up.Y<0)t90=i/240f;}
      b.Reset(new Vector3(0,4000,0),SimMath.Forward,v); b.Power=2; for(int i=1;i<=240;i++){b.Input=new PilotInput{Pitch=1,Throttle=1};b.Step();} float m2=0; for(int i=1;i<=240;i++){b.Input=new PilotInput{Pitch=1,Roll=1,Throttle=1};b.Step();m2=Math.Max(m2,b.RollRate);}
      Console.WriteLine($"rate jet roll at {v}: max {mx*57.3f:0} deg/s, 90 deg in {t90:0.00} s; while pulling {m2*57.3f:0}"); }
    return 0; } }
