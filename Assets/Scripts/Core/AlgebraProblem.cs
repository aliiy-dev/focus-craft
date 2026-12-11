using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public enum ProblemKind { Linear, LinearBothSides, System2x2, Quadratic }

/// <summary>
/// One algebra exercise with its answer and a step-by-step solution.
/// Problems are built "backwards" from a chosen integer answer, so every answer is a whole number.
/// </summary>
public class AlgebraProblem
{
    public ProblemKind Kind;
    public int Difficulty;
    public string Question;
    public string AnswerFormat;
    public int[] Answers;
    public bool OrderMatters;
    public List<string> Steps = new List<string>();

    public string AnswerText
    {
        get
        {
            switch (Kind)
            {
                case ProblemKind.System2x2: return $"x = {Answers[0]},  y = {Answers[1]}";
                case ProblemKind.Quadratic: return $"x1 = {Answers[0]},  x2 = {Answers[1]}";
                default: return $"x = {Answers[0]}";
            }
        }
    }

    /// <summary>Reads every whole number typed by the player ("x=4", "-3, 2", "x = 1; y = -2") and compares.</summary>
    public bool Check(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return false;
        MatchCollection matches = Regex.Matches(input.Replace('−', '-'), @"-?\d+");
        if (matches.Count != Answers.Length) return false;
        var given = new int[matches.Count];
        for (int i = 0; i < given.Length; i++)
        {
            if (!int.TryParse(matches[i].Value, out given[i])) return false;
        }
        var expected = (int[])Answers.Clone();
        if (!OrderMatters)
        {
            Array.Sort(given);
            Array.Sort(expected);
        }
        for (int i = 0; i < given.Length; i++)
        {
            if (given[i] != expected[i]) return false;
        }
        return true;
    }
}

/// <summary>
/// Generates algebra problems by difficulty:
///   1 = linear equations,  2 = variables on both sides / 2x2 systems,  3 = systems / quadratic equations.
/// </summary>
public static class AlgebraGenerator
{
    public static AlgebraProblem Create(int difficulty, Random rng)
    {
        double roll = rng.NextDouble();
        switch (Math.Max(1, Math.Min(3, difficulty)))
        {
            case 1: return roll < 0.7 ? Linear(rng) : LinearBothSides(rng);
            case 2: return roll < 0.45 ? LinearBothSides(rng) : System2x2(rng);
            default: return roll < 0.4 ? System2x2(rng, 3) : Quadratic(rng);
        }
    }

    // ---------------- ax + b = c ----------------
    public static AlgebraProblem Linear(Random rng)
    {
        int a = NonZero(rng, 2, 9);
        int x = rng.Next(-12, 13);
        int b = NonZero(rng, 1, 20);
        int c = a * x + b;

        var p = new AlgebraProblem
        {
            Kind = ProblemKind.Linear,
            Difficulty = 1,
            Question = $"{Term(a, "x", true)} {Signed(b)} = {c}",
            AnswerFormat = "x = ?",
            Answers = new[] { x },
            OrderMatters = true,
        };
        p.Steps.Add($"Move {Abs(b)} to the right side:   {Term(a, "x", true)} = {c} {Signed(-b)}");
        p.Steps.Add($"Simplify:   {Term(a, "x", true)} = {c - b}");
        p.Steps.Add($"Divide both sides by {a}:   x = {c - b} / {a} = {x}");
        p.Steps.Add($"Check:   {a}·({x}) {Signed(b)} = {c}");
        return p;
    }

    // ---------------- ax + b = cx + d ----------------
    public static AlgebraProblem LinearBothSides(Random rng)
    {
        int a, c;
        do
        {
            a = NonZero(rng, 1, 9);
            c = NonZero(rng, 1, 9);
        } while (a == c);
        int x = rng.Next(-10, 11);
        int b = rng.Next(-15, 16);
        int d = (a - c) * x + b;

        var p = new AlgebraProblem
        {
            Kind = ProblemKind.LinearBothSides,
            Difficulty = 2,
            Question = $"{Term(a, "x", true)} {Signed(b)} = {Term(c, "x", true)} {Signed(d)}",
            AnswerFormat = "x = ?",
            Answers = new[] { x },
            OrderMatters = true,
        };
        p.Steps.Add($"Collect x on the left, numbers on the right:   {Term(a, "x", true)} {Term(-c, "x", false)} = {d} {Signed(-b)}");
        p.Steps.Add($"Simplify:   {Term(a - c, "x", true)} = {d - b}");
        p.Steps.Add($"Divide by {a - c}:   x = {d - b} / {a - c} = {x}");
        p.Steps.Add($"Check:   left = {a * x + b},  right = {c * x + d}");
        return p;
    }

    // ---------------- a1x + b1y = c1,  a2x + b2y = c2 (Cramer's rule) ----------------
    public static AlgebraProblem System2x2(Random rng, int difficulty = 2)
    {
        int a1, b1, a2, b2, det;
        do
        {
            a1 = NonZero(rng, 1, 6);
            b1 = NonZero(rng, 1, 6);
            a2 = NonZero(rng, 1, 6);
            b2 = NonZero(rng, 1, 6);
            det = a1 * b2 - a2 * b1;
        } while (det == 0);
        int x = rng.Next(-8, 9);
        int y = rng.Next(-8, 9);
        int c1 = a1 * x + b1 * y;
        int c2 = a2 * x + b2 * y;
        int dx = c1 * b2 - c2 * b1;
        int dy = a1 * c2 - a2 * c1;

        var p = new AlgebraProblem
        {
            Kind = ProblemKind.System2x2,
            Difficulty = difficulty,
            Question = $"{Term(a1, "x", true)} {Term(b1, "y", false)} = {c1}\n{Term(a2, "x", true)} {Term(b2, "y", false)} = {c2}",
            AnswerFormat = "x, y",
            Answers = new[] { x, y },
            OrderMatters = true,
        };
        p.Steps.Add("Cramer's rule:  D = a1·b2 - a2·b1,  Dx = c1·b2 - c2·b1,  Dy = a1·c2 - a2·c1");
        p.Steps.Add($"D = ({a1})·({b2}) - ({a2})·({b1}) = {det}");
        p.Steps.Add($"Dx = ({c1})·({b2}) - ({c2})·({b1}) = {dx}");
        p.Steps.Add($"Dy = ({a1})·({c2}) - ({a2})·({c1}) = {dy}");
        p.Steps.Add($"x = Dx / D = {dx} / {det} = {x},    y = Dy / D = {dy} / {det} = {y}");
        return p;
    }

    // ---------------- x^2 + px + q = 0 with integer roots ----------------
    public static AlgebraProblem Quadratic(Random rng)
    {
        int r1 = rng.Next(-9, 10);
        int r2 = rng.Next(-9, 10);
        int pCoef = -(r1 + r2);
        int q = r1 * r2;
        int disc = pCoef * pCoef - 4 * q;           // = (r1 - r2)^2, always a perfect square
        int root = (int)Math.Round(Math.Sqrt(disc));

        string question = "x<sup>2</sup>";
        if (pCoef != 0) question += " " + Term(pCoef, "x", false);
        if (q != 0) question += " " + Signed(q);
        question += " = 0";

        var p = new AlgebraProblem
        {
            Kind = ProblemKind.Quadratic,
            Difficulty = 3,
            Question = question,
            AnswerFormat = "x1, x2",
            Answers = new[] { r1, r2 },
            OrderMatters = false,
        };
        p.Steps.Add($"Here a = 1, b = {pCoef}, c = {q}");
        p.Steps.Add($"Discriminant:  D = b<sup>2</sup> - 4ac = {pCoef * pCoef} - ({4 * q}) = {disc}");
        p.Steps.Add($"sqrt(D) = {root}");
        p.Steps.Add($"x = (-b ± sqrt(D)) / 2 = ({-pCoef} ± {root}) / 2");
        p.Steps.Add($"x1 = {(-pCoef + root) / 2},   x2 = {(-pCoef - root) / 2}");
        p.Steps.Add($"Factored form:  (x {Signed(-r1)})(x {Signed(-r2)}) = 0");
        return p;
    }

    // ---------------- formatting helpers ----------------

    static int NonZero(Random rng, int min, int max)
    {
        int v = rng.Next(min, max + 1);
        return rng.NextDouble() < 0.5 ? -v : v;
    }

    static int Abs(int v) => Math.Abs(v);

    /// <summary>"+ 5" or "- 5"</summary>
    public static string Signed(int v) => v < 0 ? $"- {-v}" : $"+ {v}";

    /// <summary>A term like "3x", "-x", "+ 2y". The first term in an expression has no "+".</summary>
    public static string Term(int coef, string variable, bool first)
    {
        string body = Math.Abs(coef) == 1 ? variable : Math.Abs(coef) + variable;
        if (first) return coef < 0 ? "-" + body : body;
        return coef < 0 ? "- " + body : "+ " + body;
    }
}
