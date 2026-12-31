using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

/// <summary>The trial steps from the game's jets toward the real ones (docs/closer-to-real.md).</summary>
public class RealStepsTests
{
    private static (float Held, float Tight) Shape(Airframe f, FlyByWire c)
    {
        var em = EmDiagram.For(f, c, 4000f, 0f, 0f);
        return (em.SustainedRate * SimMath.Rad2Deg, em.Points.Where(p => p.Envelope > 0f).Min(p => p.Speed / p.Envelope) * 3.28084f);
    }

    [Test]
    public void NoStepIsTheGamesJets()
    {
        Assert.That(RealSteps.RateFrame(0).EmptyMass, Is.EqualTo(JetAero.RateJet().EmptyMass));
        Assert.That(RealSteps.RadiusFrame(0).EmptyMass, Is.EqualTo(JetAero.RadiusJet().EmptyMass));
        Assert.That(RealSteps.RateComputer(0).MaxG, Is.EqualTo(JetAero.RateJetComputer().MaxG));
    }

    [TestCase(1, 16.2f, 13.7f, 2384f, 1384f)]
    [TestCase(2, 14.8f, 12.1f, 2602f, 1565f)]
    public void EachStepTurnsSlowerAndWidensBothGaps(int step, float rateHeld, float radiusHeld, float rateTight, float radiusTight)
    {
        var (r0, d0) = (Shape(RealSteps.RateFrame(0), RealSteps.RateComputer(0)), Shape(RealSteps.RadiusFrame(0), JetAero.RadiusJetComputer()));
        var (r, d) = (Shape(RealSteps.RateFrame(step), RealSteps.RateComputer(step)), Shape(RealSteps.RadiusFrame(step), JetAero.RadiusJetComputer()));
        Assert.Multiple(() =>
        {
            Assert.That(r.Held, Is.EqualTo(rateHeld).Within(0.15f));
            Assert.That(d.Held, Is.EqualTo(radiusHeld).Within(0.15f));
            Assert.That(r.Tight, Is.EqualTo(rateTight).Within(15f));
            Assert.That(d.Tight, Is.EqualTo(radiusTight).Within(15f));
            Assert.That(r.Held - d.Held, Is.GreaterThan(r0.Held - d0.Held));
            Assert.That(r.Tight - d.Tight, Is.GreaterThan(r0.Tight - d0.Tight));
        });
    }
}
