using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-367: the Command Circuit smoke steps: open the circuit, press START on trial 1 (its puzzle board opens), press that board's Back (the circuit is up again), then the circuit's own Back (Home).</summary>
    public sealed partial class SmokeRoute
    {
        private IEnumerator CircuitSteps()
        {
            MethodInfo open = FindByName("OpenSoloCircuit", 0);
            if (open == null) { Report("circuit: open", false, "no HomePagePresenter.OpenSoloCircuit"); yield break; }
            try { open.Invoke(_home, BindingFlags.OptionalParamBinding | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[0], null); }
            catch (Exception e) { Report("circuit: open", false, "opening threw " + (e.InnerException ?? e).Message); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            GameObject circuit = null; float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < until && (circuit = ActiveCanvas(new[] { SoloCircuitPresenter.CanvasName })) == null) yield return null;
            if (circuit == null || VisibleGraphics(circuit) < MinVisibleGraphics) { Report("circuit: open", false, "the Command Circuit is not shown"); yield break; }
            Report("circuit: open", true, VisibleGraphics(circuit) + " visible graphics");

            Button start = null; Transform list = circuit.transform.Find("TrialList");
            if (list != null) foreach (Transform card in list) { Button b = card.Find("Btn_Play")?.GetComponent<Button>(); if (b != null && b.interactable && b.gameObject.activeInHierarchy) { start = b; break; } }
            if (start == null) { Report("circuit: START trial 1", false, "no interactable Btn_Play on any trial card (all cleared, locked or missing)"); yield break; }
            string why = ClickReal(start, out _);
            if (why != null) { Report("circuit: START trial 1", false, "press: " + why); yield break; }
            GameObject board = null; until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < until && (board = ActiveCanvas(new[] { TacticalPuzzlePresenter.CanvasName })) == null) yield return null;
            if (board == null || VisibleGraphics(board) < MinVisibleGraphics) { Report("circuit: START trial 1", false, "the puzzle board did not open"); yield break; }
            Report("circuit: START trial 1", true, "the puzzle board is up (" + VisibleGraphics(board) + " visible graphics)");
            yield return new WaitForSecondsRealtime(SettleSeconds);      // CR-401: the board fades in; a press during the fade finds nothing under the pointer

            Button back = FindBack(board);
            if (back == null) { Report("circuit: board Back", false, "no Back on the puzzle board"); yield break; }
            string backWhy = ClickReal(back, out _); yield return new WaitForSecondsRealtime(1.0f);
            if (backWhy != null) { Report("circuit: board Back", false, "press " + PathOf(back.transform) + ": " + backWhy); yield break; }
            if (ActiveCanvas(new[] { TacticalPuzzlePresenter.CanvasName }) != null) { Report("circuit: board Back", false, "the puzzle board is still up after its Back (" + PathOf(back.transform) + ")"); yield break; }
            circuit = ActiveCanvas(new[] { SoloCircuitPresenter.CanvasName });
            if (circuit == null) { Report("circuit: board Back", false, "the circuit is not shown again after the board's Back"); yield break; }
            Report("circuit: board Back", true, "the circuit is up again");

            Button cback = FindBack(circuit);
            if (cback != null)
            {
                string cWhy = ClickReal(cback, out _); yield return new WaitForSecondsRealtime(1.0f);
                if (cWhy != null) { Report("circuit: Back to Home", false, "press " + PathOf(cback.transform) + ": " + cWhy); yield break; }
                float homeUntil = Time.realtimeSinceStartup + StepTimeoutSeconds;
                while (Time.realtimeSinceStartup < homeUntil && !HomeShown()) yield return null;
            }
            Report("circuit: Back to Home", HomeShown(), HomeShown() ? "Home is shown" : "Home is not shown (" + HomeState() + ")");
        }
    }
}
