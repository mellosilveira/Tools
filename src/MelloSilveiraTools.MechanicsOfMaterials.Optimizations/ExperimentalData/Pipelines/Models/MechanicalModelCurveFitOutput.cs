using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

/// <summary>
/// Output for mechanical model curve fitting steps containing optimized constitutive parameters,
/// coefficient of determination (<see cref="RSquared"/>), and goodness-of-fit evaluation metrics.
/// </summary>
/// <param name="CurveSegments">The experimental curve segments associated with this fit (ignored during JSON serialization to prevent persisting massive raw point arrays in database payloads).</param>
/// <param name="ConfidenceIntervals">The list of optimized parameters with their point estimates, confidence intervals, and property names.</param>
/// <param name="ConstitutiveParameters">The optimized material constitutive parameters.</param>
/// <param name="GoodnessOfFit">Goodness-of-fit and information-criterion evaluation metrics (<c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, sample count, and parameter count).</param>
/// <param name="AcceptedRange">The strain range within which the parameters are valid.</param>
/// <param name="LoadResponseRelationship">The physical load-response relationship (e.g. StressStrain).</param>
/// <param name="ViscoelasticEffect">The active viscoelastic regime (currently only <see cref="ViscoelasticEffect.Relaxation"/> is supported).</param>
/// <param name="RampTimeConsideration">Strategy used for handling finite loading ramp times.</param>
/// <param name="RSquared">The coefficient of determination (<c>R²</c>) of the fit.</param>
/// <param name="Iterations">The total number of optimization iterations executed.</param>
public sealed record MechanicalModelCurveFitOutput(
    IReadOnlyList<CurveSegment> CurveSegments,
    IReadOnlyList<MechanicalModelParameterConfidenceInterval> ConfidenceIntervals,
    ConstitutiveParameters ConstitutiveParameters,
    GoodnessOfFitMetrics GoodnessOfFit,
    AcceptedRange AcceptedRange,
    LoadResponseRelationship LoadResponseRelationship,
    ViscoelasticEffect ViscoelasticEffect,
    RampTimeConsideration RampTimeConsideration,
    double RSquared,
    int Iterations);
