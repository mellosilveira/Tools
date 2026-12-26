using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;

namespace UnitTests.MechanicsOfMaterials.Models.MechanicalModels;

/// <summary>
/// Unit tests verifying copy constructors across the <see cref="MechanicalModelOutput"/> hierarchy.
/// </summary>
public class MechanicalModelOutputDeltaTests
{
    [Fact]
    public void SpecializedOutputs_RecordCloning_PreserveDerivedAndBaseProperties()
    {
        MechanicalModelOutput emptyBase = new() { Time = 1.0 };
        MechanicalModelOutput baseCopy = emptyBase with { };
        Assert.Equal(1.0, baseCopy.Time);
        Assert.Null(baseCopy.Strain);

        ElasticModelOutput elastic = new() { Time = 2.0, Stress = 20.0, Stiffness = 200.0 };
        ElasticModelOutput elasticCopy = elastic with { };
        Assert.Equal(200.0, elasticCopy.Stiffness);

        ViscoelasticModelOutput visco = new() { Time = 2.0, RelaxationFunction = 20.0 };
        ViscoelasticModelOutput viscoCopy = visco with { };
        Assert.Equal(20.0, viscoCopy.RelaxationFunction);

        MaxwellModelOutput maxwell = new() { Time = 2.0, Stress = 20.0, RelaxationTime = 4.0 };
        MaxwellModelOutput maxwellCopy = maxwell with { };
        Assert.Equal(4.0, maxwellCopy.RelaxationTime);

        ModifiedSuperpositionMethodOutput msm = new() { Time = 2.0, InitialYoungModulus = 100.0, StressRelaxationRate = -0.4 };
        ModifiedSuperpositionMethodOutput msmCopy = msm with { };
        Assert.Equal(100.0, msmCopy.InitialYoungModulus);
        Assert.Equal(-0.4, msmCopy.StressRelaxationRate);

        QuasiLinearModelOutput quasi = new()
        {
            Time = 2.0,
            ReducedRelaxationFunction = 0.5,
            ElasticResponse = 20.0,
            ElasticForceResponse = 40.0,
            StressByReducedRelaxationFunctionDerivative = 20.0,
            StressByConvolutionDerivative = 20.0
        };
        QuasiLinearModelOutput quasiCopy = quasi with { };
        Assert.Equal(0.5, quasiCopy.ReducedRelaxationFunction);
        Assert.Equal(20.0, quasiCopy.ElasticResponse);
        Assert.Equal(40.0, quasiCopy.ElasticForceResponse);

        SchaperyModelOutput schapery = new() { Time = 2.0, TransientRelaxationFunction = 15.0 };
        SchaperyModelOutput schaperyCopy = schapery with { };
        Assert.Equal(15.0, schaperyCopy.TransientRelaxationFunction);
    }
}
