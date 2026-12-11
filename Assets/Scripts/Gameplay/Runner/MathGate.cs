using TMPro;
using UnityEngine;

/// <summary>
/// Focus Gate: an arch over the track with an equation and three answers, one per lane.
/// Run through the lane with the right answer to raise the score multiplier.
/// A wrong lane is not deadly, it only resets the multiplier.
/// </summary>
public class MathGate : MonoBehaviour
{
    [SerializeField] TextMeshPro question;
    [SerializeField] TextMeshPro[] answers = new TextMeshPro[3];
    [SerializeField] Renderer[] panels = new Renderer[3];

    int correctLane;

    public string Question { get; private set; }
    public string Solution { get; private set; }
    public bool Announced { get; set; }

    public void Setup(string equation, int[] options, int correct, string solution)
    {
        Question = equation;
        Solution = solution;
        correctLane = correct;
        question.text = equation;
        for (int i = 0; i < 3; i++) answers[i].text = "x = " + options[i];
    }

    /// <summary>Colors the panels green / red and returns whether the runner's lane was right.</summary>
    public bool Pass(int lane)
    {
        for (int i = 0; i < 3; i++)
        {
            var block = new MaterialPropertyBlock();
            Color c = i == correctLane ? new Color(0.3f, 0.9f, 0.5f) : new Color(0.9f, 0.3f, 0.35f);
            block.SetColor("_BaseColor", c);
            block.SetColor("_EmissionColor", c * 2f);
            panels[i].SetPropertyBlock(block);
        }
        return lane == correctLane;
    }
}
