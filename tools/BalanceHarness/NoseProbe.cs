using System; using System.Numerics; using AllTheCircles.Sim; using AllTheCircles.Sim.Flight;
static class NoseProbe {
  public static int Run() {
    foreach (var t in new[]{AircraftType.Base, AircraftType.RadiusJet, AircraftType.RateJet}) foreach (var v in new[]{110f,150f}) foreach (var over in new[]{false,true}) {
      var d = AircraftDefs.Get(t); var b = new FlightBody{Frame=d.Frame,Fbw=d.Fbw};
      b.Reset(new Vector3(0,4000,0), SimMath.Forward, v); b.Power=2f;
      // a wings-vertical pull, so gravity neither helps nor hinders the turn
      b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -MathF.PI/2));
      Vector3 n0=b.Forward, p0=b.Velocity; float e0=b.Position.Y+v*v/(2*SimMath.G); float maxA=0; float stall=-1; string o="";
      for(int i=1;i<=480;i++){ b.Input=new PilotInput{Pitch=1,Throttle=1,OverPull=over}; b.Step(); maxA=Math.Max(maxA,b.Alpha); if(b.InStall&&stall<0)stall=i/240f;
        if(i%240==0){float e=b.Position.Y+b.Speed*b.Speed/(2*SimMath.G); o+=$" | {i/240}s nose {SimMath.Angle(n0,b.Forward)*57.3f:0} path {SimMath.Angle(p0,b.Velocity)*57.3f:0} speed {b.Speed:0} energy {e-e0:0}m";}}
      Console.WriteLine($"{t} {v} m/s over={over}{o} | max alpha {maxA*57.3f:0} stall {stall:0.0}");
    } return 0; } }
