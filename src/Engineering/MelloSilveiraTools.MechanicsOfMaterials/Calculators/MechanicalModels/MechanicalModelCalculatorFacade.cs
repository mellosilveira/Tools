using MelloSilveiraTools.MechanicsOfMaterials.Caching;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <inheritdoc cref="IMechanicalModelCalculatorFacade"/>
public class MechanicalModelCalculatorFacade : IMechanicalModelCalculatorFacade
{
    private readonly Type _calculatorType;

    /// <summary>
    /// Cached compiled invoker for the underlying displacement calculation method.
    /// </summary>
    private readonly Func<object, object?[], object> _invokeDisplacement;

    /// <summary>
    /// Cached compiled invoker for the underlying force calculation method.
    /// </summary>
    private readonly Func<object, object?[], object> _invokeForce;

    /// <summary>
    /// Cached compiled invoker for the underlying stress calculation method.
    /// </summary>
    private readonly Func<object, object?[], object> _invokeStress;

    /// <summary>
    /// Cached compiled invoker for the underlying strain calculation method.
    /// </summary>
    private readonly Func<object, object?[], object> _invokeStrain;

    /// <summary>
    /// An optimized array containing pre-fetched reflection metadata and compiled invokers for specific parameter calculation loops.
    /// </summary>
    private readonly CalculatorMethodData[]? _calculatorMethodDataList;

    /// <summary>
    /// Factory delegate compiled to instantly instantiate instances of the target projection output model without instantiation overhead.
    /// </summary>
    private readonly Func<MechanicalModelOutput>? _outputFactory;

    /// <summary>
    /// Fast-access dictionary containing compiled property-setter expressions mapped by property names for the designated output type.
    /// </summary>
    private readonly Dictionary<string, Action<object, object>>? _outputPropertySetters;

    /// <summary>
    /// Delegate targeting the boundary condition's function to compute the boundary value and its first-order time derivative concurrently.
    /// </summary>
    private readonly Func<double, (double Value, double Derivative)>? _calculateValueAndDerivativeMethod;

    /// <summary>
    /// The target property identifier on the output instance where the independent boundary condition value is mirrored.
    /// </summary>
    private readonly string? _outputParameterValueName;

    /// <summary>
    /// The target property identifier on the output instance where the independent boundary condition's temporal derivative is mirrored.
    /// </summary>
    private readonly string? _outputParameterDerivativeName;

    /// <summary>
    /// Mutable parameter buffer dictionary passing time, input data models, and boundary states into the compiled reflection invokers.
    /// </summary>
    private readonly Dictionary<string, object>? _inputParameters;

    /// <summary>
    /// State map tracking independent variables and current integration times to initialize the freshly generated output objects.
    /// </summary>
    private readonly Dictionary<string, object>? _outputParameters;
    private readonly IMechanicalModelTypeCache _cache;
    private readonly object _calculator;

    public MechanicalModelCalculatorFacade(IMechanicalModelTypeCache cache, object calculator)
    {
        _calculatorType = calculator.GetType();
        _invokeDisplacement = cache.GetOrAddMethodInvoker(_calculatorType, nameof(IMechanicalModelCalculator<>.CalculateDisplacement));
        _invokeForce = cache.GetOrAddMethodInvoker(_calculatorType, nameof(IMechanicalModelCalculator<>.CalculateForce));
        _invokeStress = cache.GetOrAddMethodInvoker(_calculatorType, nameof(IMechanicalModelCalculator<>.CalculateStress));
        _invokeStrain = cache.GetOrAddMethodInvoker(_calculatorType, nameof(IMechanicalModelCalculator<>.CalculateStrain));

        _cache = cache;
        _calculator = calculator;
    }

    /// <summary>
    /// Initializes a secondary instance of the <see cref="MechanicalModelCalculatorFacade"/> class optimized for iterative time-history simulations.
    /// </summary>
    /// <param name="parameterConverter">Converter translating continuum strain trajectories into macroscopic displacement outputs when running in <see cref="LoadResponseRelationship.ForceDisplacement"/> mode.</param>
    /// <param name="cache">The high-performance type metadata cache mechanism.</param>
    /// <param name="outputType">The explicit projection model type representing the output structure.</param>
    /// <param name="calculator">The specific mathematical mechanical solver instance.</param>
    /// <param name="input">The operational boundaries, specimen geometry, and time configurations.</param>
    public MechanicalModelCalculatorFacade(
        IMechanicalParameterConverter parameterConverter,
        IMechanicalModelTypeCache cache,
        Type outputType,
        object calculator,
        GenericMechanicalModelInput input) : this(cache, calculator)
    {
        ArgumentNullException.ThrowIfNull(input);

        _calculatorMethodDataList = cache.GetOrAddMethodDataList(_calculatorType, input.LoadResponseRelationship, input.ViscoelasticEffect);
        _outputFactory = cache.GetOrAddOutputFactory(outputType);
        _outputPropertySetters = cache.GetOrAddPropertySetters(outputType);

        switch (input.LoadResponseRelationship, input.ViscoelasticEffect)
        {
            case (LoadResponseRelationship.ForceDisplacement, ViscoelasticEffect.Relaxation):
                SpecimenParameter specimen = input.Specimen!;
                MechanicalParameter strainParameter = input.Strain;
                _calculateValueAndDerivativeMethod = time =>
                {
                    (double strain, double strainDerivative) = strainParameter.CalculateValueAndDerivative(time);
                    _inputParameters![ParameterNameConstant.Strain] = strain;
                    _inputParameters[ParameterNameConstant.StrainDerivative] = strainDerivative;
                    double displacement = parameterConverter.CalculateDisplacementFromStrain(specimen, strain);
                    double displacementDerivative = parameterConverter.CalculateDisplacementDerivativeFromStrain(specimen, strain, strainDerivative);
                    return (displacement, displacementDerivative);
                };
                _outputParameterValueName = nameof(MechanicalModelOutput.Displacement);
                _outputParameterDerivativeName = nameof(MechanicalModelOutput.DisplacementDerivative);
                break;

            case (LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation):
                MechanicalParameter stressStrainParameter = input.Strain;
                _calculateValueAndDerivativeMethod = time =>
                {
                    (double strain, double strainDerivative) = stressStrainParameter.CalculateValueAndDerivative(time);
                    _inputParameters![ParameterNameConstant.Strain] = strain;
                    _inputParameters[ParameterNameConstant.StrainDerivative] = strainDerivative;
                    return (strain, strainDerivative);
                };
                _outputParameterValueName = nameof(MechanicalModelOutput.Strain);
                _outputParameterDerivativeName = nameof(MechanicalModelOutput.StrainDerivative);
                break;

            default:
                throw new ArgumentOutOfRangeException($"{nameof(input.LoadResponseRelationship)} and {nameof(input.ViscoelasticEffect)}");
        }

        _inputParameters = new(capacity: 4) { { ParameterNameConstant.MechanicalModelInput, input } };
        _outputParameters = new(capacity: 3);
    }

    /// <inheritdoc/>
    public MechanicalModelOutput Calculate(double time)
    {
        (double value, double derivative) = _calculateValueAndDerivativeMethod!(time);

        _inputParameters![ParameterNameConstant.Time] = time;

        _outputParameters![nameof(MechanicalModelOutput.Time)] = time;
        _outputParameters[_outputParameterValueName!] = value;
        _outputParameters[_outputParameterDerivativeName!] = derivative;

        MechanicalModelOutput output = _outputFactory!();

        foreach (KeyValuePair<string, object> entry in _outputParameters)
        {
            Action<object, object> setter = _outputPropertySetters![entry.Key];
            setter(output, entry.Value);
        }

        foreach (CalculatorMethodData data in _calculatorMethodDataList!)
        {
            object[] methodParameters = [.. data.ParameterNames.Select(name => _inputParameters[name])];
            object methodValue = data.Invoker(_calculator, methodParameters);
            _outputPropertySetters![data.PropertyName](output, methodValue);
        }

        return output;
    }

    /// <inheritdoc/>
    public double CalculateDisplacement(GenericMechanicalModelInput input, double time) => (double)_invokeDisplacement(_calculator, [input, time]);

    /// <inheritdoc/>
    public double CalculateForce(GenericMechanicalModelInput input, double time) => (double)_invokeForce(_calculator, [input, time]);

    /// <inheritdoc/>
    public double CalculateStress(GenericMechanicalModelInput input, double time) => (double)_invokeStress(_calculator, [input, time]);

    /// <inheritdoc/>
    public double CalculateStrain(GenericMechanicalModelInput input, double time) => (double)_invokeStrain(_calculator, [input, time]);

    /// <summary>
    /// Contains standard literal parameter name constants used across the meta-programming routing infrastructure.
    /// </summary>
    private class ParameterNameConstant
    {
        /// <summary>Identifier for the configuration parameter model instance argument.</summary>
        public const string MechanicalModelInput = "input";

        /// <summary>Identifier for the current step timeline argument.</summary>
        public const string Time = "time";

        /// <summary>Identifier for structural force bounds.</summary>
        public const string Force = "force";

        /// <summary>Identifier for macrostructural kinematic displacements.</summary>
        public const string Displacement = "displacement";

        /// <summary>Identifier for the kinematic velocity of structural displacements.</summary>
        public const string DisplacementDerivative = "displacementDerivative";

        /// <summary>Identifier for the continuum Cauchy stress bounds.</summary>
        public const string Stress = "stress";

        /// <summary>Identifier for the material Green-Lagrange or infinitesimal strains.</summary>
        public const string Strain = "strain";

        /// <summary>Identifier for the material strain rate deformation tensor component.</summary>
        public const string StrainDerivative = "strainDerivative";
    }
}