# MelloSilveiraTools.Mathematics

High-performance numerical analysis and mathematical calculation library designed for scientific computing and mechanics of materials, with **zero external NuGet dependencies** and full **Native AOT compatibility**.

---

## 1. Key Capabilities

- **Symbolic-Like Function Hierarchy:** Base `Function` class with lazy analytical `Derivative` and `Integral` properties. Concrete implementations include:
  - `PolynomialFunction`, `ExponentialFunction`, `PowerLaw`, `SineFunction`, `CosineFunction`, and `ConstantFunction`.
  - Instantiated dynamically via `FunctionFactory`.
- **Mathematical Expressions:**
  - `MathExpression`: Linear combinations of heterogeneous functions.
  - `PronySeries`: Exponential decay series ($c + \sum a_n e^{b_n x}$) essential for viscoelastic relaxation spectrum modeling.
- **Differential Equation Solvers:**
  - Second-order dynamic ODE solvers: `NewmarkMethod` and `NewmarkBetaMethod` (keyed `IDifferentialEquationMethod`).
- **Numerical Calculus:**
  - Numerical Integration: `SimpsonRuleIntegration` (closed composite rule) and `GaussLegendreIntegration` (open composite 3-point rule) implementing `IIntegration`.
  - Zero-Allocation Quadrature Convention: `IntegralInput` is a `readonly record struct`, and `IIntegration.Calculate<TState>(state, static (state, x) => ..., input)` is the sole integration entry point—enforcing explicit value-type state passing with `static` lambdas to eliminate per-call closure and delegate heap allocations in hereditary integrals and optimization loops.
  - Finite Difference Differentiation: `Differentiation` (`IDifferentiation`).
- **Root-Finding Algorithms (`IRootFinding`):**
  - High-precision, non-throwing bracketed root-finders: `BrentMethod`, `BisectionMethod`, and `StepByStepMethod`.
- **Statistics & 3D Geometry:**
  - `StatisticsCalculator`: Mean, variance, standard deviation, and covariance.
  - `Vector3D`, `Point3D`: Invariant-culture 3D vector algebra (`CultureInfo.InvariantCulture`).

---

## 2. Installation

```bash
dotnet add package MelloSilveiraTools.Mathematics
```

---

## 3. Quick Start

### Evaluating Analytical Derivatives and Integrals

```csharp
using MelloSilveiraTools.Mathematics.Functions;

// Define a polynomial: f(x) = 2 + 3x + 4x^2
PolynomialFunction poly = new([2.0, 3.0, 4.0]);

double valueAt2 = poly.Evaluate(2.0); // 2 + 6 + 16 = 24.0

// Obtain the exact analytical derivative: f'(x) = 3 + 8x
Function derivative = poly.Derivative;
double slopeAt2 = derivative.Evaluate(2.0); // 3 + 16 = 19.0
```

### Root-Finding with Brent's Method

```csharp
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;

BrentMethod brent = new();
RootFindingInput input = new(InitialPoint: 0.0, FinalPoint: 5.0, Tolerance: 1e-7, MaxIterations: 100);
// Find root of f(x) = x^2 - 4 in interval [0, 5]
(double root, double error) = brent.FindRoot(input, x => x * x - 4.0);
// root ≈ 2.0
```

---

## 4. Dependency Injection & Technical Invariants

- **DI Entry Point:** `MathematicsDependencyInjection.AddMathematicsServices(MathematicsSettings?)`.
  - **Keyed Numerical Algorithms:** `IDifferentialEquationMethod` (`Newmark`, `NewmarkBeta`), `IIntegration` (`Simpson`, `GaussLegendre`), `IRootFinding` (`BisectionMethod`, `BrentMethod`, `StepByStepMethod`).
  - **Default Non-Keyed Bindings:** When `MathematicsSettings` is provided, `IDifferentialEquationMethod`, `IIntegration`, and `IRootFinding` resolve to the configured default algorithms; otherwise, no non-keyed default bindings are registered.
  - **Singletons (thread-safe):** `IDifferentiation`, `FunctionFactory`, `IStatisticsCalculator`, `IGoodnessOfFitCalculator`.
- **Serialization:** `PronySeries` primary constructor is annotated with `[method: JsonConstructor]` for deterministic `System.Text.Json` round-trips.
- **AOT & Culture Invariance:** Zero third-party NuGet dependencies; `IsAotCompatible = true`; invariant-culture numerical parsing/formatting throughout.

---

## 5. Numerical Integration: Mathematical Formulation & Applicability

### 5.1 Closed vs. Open Quadrature Rules
- **`SimpsonRuleIntegration` (`IntegrationMethodType.Simpson`):** Composite closed Newton–Cotes quadrature (Simpson 1/3 and 3/8 rules). It samples the interval endpoints $x_0 = a$ and $x_N = b$, achieving exactness for polynomials up to degree $3$ when $f \in C^4([a, b])$.
- **`GaussLegendreIntegration` (`IntegrationMethodType.GaussLegendre`):** Composite 3-point open Gauss–Legendre quadrature. It evaluates integrands strictly at interior nodes of every subinterval ($a_i < x < b_i$), avoiding boundary evaluations $x = a$ and $x = b$.

### 5.2 Composite 3-Point Gauss–Legendre Formulation
Given $\int_a^b f(x)\,dx$ with length $L = b - a > 0$ and step $h > 0$ dividing $L$:

1. **Interval partition:**
   $$N = \operatorname{round}\!\left(\frac{b - a}{h}\right), \qquad d = \frac{h}{2}, \qquad m_i = a + \left(i + \frac{1}{2}\right)h$$

2. **Affine transformation of each subinterval $[a_i, b_i]$ onto $[-1, 1]$:**
   $$x(\xi) = m_i + d\,\xi, \qquad dx = d\,d\xi, \qquad \xi \in (-1, 1)$$

3. **Roots of the degree-3 Legendre polynomial $P_3(\xi) = \frac{1}{2}(5\xi^3 - 3\xi) = 0$ and weights $w_j = \frac{2}{(1 - \xi_j^2)[P'_3(\xi_j)]^2}$:**
   $$\xi_0 = -\sqrt{\frac{3}{5}}, \quad \xi_1 = 0, \quad \xi_2 = +\sqrt{\frac{3}{5}}; \qquad w_0 = \frac{5}{9}, \quad w_1 = \frac{8}{9}, \quad w_2 = \frac{5}{9}$$

4. **Composite quadrature sum (exact for polynomials up to degree $2p - 1 = 5$, global error $O(h^6)$):**
   $$\int_a^b f(x)\,dx \approx d \sum_{i=0}^{N-1} \left[ \frac{5}{9}\,f\!\left(m_i - d\sqrt{\frac{3}{5}}\right) + \frac{8}{9}\,f(m_i) + \frac{5}{9}\,f\!\left(m_i + d\sqrt{\frac{3}{5}}\right) \right]$$

### 5.3 Applicability to Weakly Singular Convolution Kernels
For improper integrals with an integrable algebraic endpoint singularity at $x = b$ (such as power-law convolution kernels of the form $\int_0^t (t - \tau)^{-n}\,g(\tau)\,d\tau$ with $0 < n < 1$):
- Closed rules sample $\tau = t$, yielding $(t - t)^{-n} = 0^{-n} = +\infty$.
- Composite 3-point Gauss–Legendre keeps every node strictly inside $(0, t)$, preserving a positive boundary clearance:
  $$t - \tau_{\max} = d\left(1 - \sqrt{\frac{3}{5}}\right) = \frac{h}{2}\left(1 - \sqrt{\frac{3}{5}}\right) \approx 0.1127\,h > 0$$

---

## 6. Bibliography

1. **ABRAMOWITZ, M.; STEGUN, I. A. (Eds.).** *Handbook of Mathematical Functions with Formulas, Graphs, and Mathematical Tables*. National Bureau of Standards (NIST), Applied Mathematics Series No. 55, 1964. Chapter 25 (*Numerical Methods*), Section 25.4 (*Integration*).
2. **BURDEN, R. L.; FAIRES, J. D.; BURDEN, A. M.** *Numerical Analysis*. Cengage Learning (formerly Brooks/Cole Cengage Learning), Chapter 4 (*Numerical Differentiation and Integration* — Section *Gaussian Quadrature*).

---

## 7. Dependencies

- `MelloSilveiraTools.Core`
- *Zero third-party NuGet dependencies*
