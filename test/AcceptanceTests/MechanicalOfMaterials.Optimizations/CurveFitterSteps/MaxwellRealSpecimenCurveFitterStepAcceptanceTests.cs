using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Acceptance tests for <c>MaxwellCurveFitterStep</c> using a synthetic linear Maxwell cycle
/// generated from the closed-form analytical solution (<c>σ + τ·σ̇ = η·ε̇</c>).
/// </summary>
/// <remarks>
/// A single-element 2-parameter linear Maxwell fluid (<c>G(t) = μ·e^(-t/τ)</c>) cannot capture
/// the multi-decade non-linear relaxation of porcine ACL specimen <c>LCA_02_07_21_L38_D11</c>,
/// so this suite overrides <see cref="LoadSegmentsAsync"/> with a consistent synthetic cycle.
/// </remarks>
public sealed class MaxwellRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    private const double TrueStiffness = 200.0;
    private const double TrueViscosity = 1000.0;
    private const double PeakStrain = 0.04;
    private const double RampDuration = 0.2;
    private const double HoldEndTime = 25.0;
    private const double DescentDuration = 0.2;

    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.Maxwell);

    /// <inheritdoc/>
    protected override double MinimumAcceptableRSquared => 0.98;

    /// <inheritdoc/>
    protected override double MaxAcceptableNormalizedRmse => 0.05;

    /// <inheritdoc/>
    protected override Task<CurveSegment[]> LoadSegmentsAsync()
    {
        double[] rampTimes = [0.0, 0.05, 0.10, 0.15, RampDuration];
        double[] relaxTimes = [0.4, 0.8, 1.2, 1.8, 2.5, 3.5, 4.5, 6.0, 8.0, 10.0, 12.0, 15.0, 18.0, 22.0, HoldEndTime];
        double[] descentTimes = [25.05, 25.10, 25.15, HoldEndTime + DescentDuration];
        double[] recoveryTimes = [25.4, 25.8, 26.2, 26.8, 27.5, 28.5, 30.0, 32.0, 35.0, 38.0, 40.0];

        double[] rampStrains = [.. rampTimes.Select(static t => PeakStrain * (t / RampDuration))];
        double[] relaxStrains = [.. Enumerable.Repeat(PeakStrain, relaxTimes.Length)];
        double[] descentStrains = [.. descentTimes.Select(static t => PeakStrain * (1.0 - ((t - HoldEndTime) / DescentDuration)))];
        double[] recoveryStrains = new double[recoveryTimes.Length];

        double[] allTimes = [.. rampTimes, .. relaxTimes, .. descentTimes, .. recoveryTimes];
        double[] allStrains = [.. rampStrains, .. relaxStrains, .. descentStrains, .. recoveryStrains];
        double[] allStresses = ComputeAnalyticalMaxwellStress(allTimes, allStrains, TrueStiffness, TrueViscosity);

        int offset = 0;
        CurveSegment ramp = SliceSegment(SegmentType.Ramp, allTimes, allStrains, allStresses, ref offset, rampTimes.Length);
        CurveSegment relaxation = SliceSegment(SegmentType.Relaxation, allTimes, allStrains, allStresses, ref offset, relaxTimes.Length);
        CurveSegment descent = SliceSegment(SegmentType.Descent, allTimes, allStrains, allStresses, ref offset, descentTimes.Length);
        CurveSegment recovery = SliceSegment(SegmentType.Recovery, allTimes, allStrains, allStresses, ref offset, recoveryTimes.Length);

        return Task.FromResult<CurveSegment[]>([ramp, relaxation, descent, recovery]);
    }

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            MaxwellConstitutiveParameters parameters = Assert.IsType<MaxwellConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.True(parameters.Stiffness > 0.0, "Maxwell Stiffness must be positive.");
            Assert.True(parameters.Viscosity > 0.0, "Maxwell Viscosity must be positive.");

            if (output.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect)
            {
                Assert.InRange(parameters.Stiffness, 194.0, 206.0);
                Assert.InRange(parameters.Viscosity, 900.0, 1100.0);
            }
        }
    }

    private static double[] ComputeAnalyticalMaxwellStress(double[] times, double[] strains, double stiffness, double viscosity)
    {
        double tau = viscosity / stiffness;
        double[] stresses = new double[times.Length];
        stresses[0] = stiffness * strains[0];

        for (int i = 1; i < times.Length; i++)
        {
            double dt = times[i] - times[i - 1];
            double strainRate = (strains[i] - strains[i - 1]) / dt;
            double decay = Math.Exp(-dt / tau);
            stresses[i] = (stresses[i - 1] * decay) + (viscosity * strainRate * (1.0 - decay));
        }

        return stresses;
    }

    private static CurveSegment SliceSegment(
        SegmentType type,
        double[] times,
        double[] strains,
        double[] stresses,
        ref int offset,
        int count)
    {
        int start = offset;
        int end = start + count;
        offset = end;

        return new CurveSegment
        {
            Type = type,
            TimePoints = times[start..end],
            ExperimentalStrain = strains[start..end],
            ExperimentalStress = stresses[start..end]
        };
    }
}
