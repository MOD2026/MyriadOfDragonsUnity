using UnityEngine;

namespace MyriadOfDragons.UI
{
    public static class BattleTouchLayout
    {
        public enum Mode { Full12, Full8, ReplaceClosed, ReplaceOpen, TutorialClosed, TutorialOpen, NormalOpen }

        public sealed class Layout
        {
            public readonly bool Combat;
            public readonly int SpellCount;
            public readonly float GapUsed;
            public readonly Mode Mode;
            public readonly Rect Leave, Energy, HandViewport, PeekRect;
            public readonly Rect[] Spells;
            public readonly Rect Hand1, Hand2, Hand3, Hand4, Hand5;
            public readonly Rect Auto, Confirm, Undo, SpeedPause, Skip, ContinueCell, DoneCell;
            public readonly Rect Reinforce1, Reinforce2, Reinforce3;

            internal Layout(bool combat, int spellCount, float gapUsed, Mode presentationMode, Rect leave, Rect energy, Rect handViewport, Rect peekRect, Rect[] spells,
                Rect hand1, Rect hand2, Rect hand3, Rect hand4, Rect hand5,
                Rect auto, Rect confirm, Rect undo, Rect speedPause, Rect skip, Rect continueCell, Rect doneCell,
                Rect reinforce1, Rect reinforce2, Rect reinforce3)
            {
                Combat = combat; SpellCount = spellCount; GapUsed = gapUsed; Mode = presentationMode;
                Leave = leave; Energy = energy; HandViewport = handViewport; PeekRect = peekRect; Spells = spells;
                Hand1 = hand1; Hand2 = hand2; Hand3 = hand3; Hand4 = hand4; Hand5 = hand5;
                Auto = auto; Confirm = confirm; Undo = undo; SpeedPause = speedPause; Skip = skip;
                ContinueCell = continueCell; DoneCell = doneCell;
                Reinforce1 = reinforce1; Reinforce2 = reinforce2; Reinforce3 = reinforce3;
            }

            public Rect[] ActiveRects()
            {
                if (!Combat) return new[] { Leave, Energy, HandViewport, Auto, Confirm, Undo };
                int activeCount;
                if (Mode == BattleTouchLayout.Mode.TutorialClosed) activeCount = SpellCount + 3;
                else if (Mode == BattleTouchLayout.Mode.TutorialOpen || Mode == BattleTouchLayout.Mode.NormalOpen) activeCount = SpellCount + 6;
                else activeCount = Mode == BattleTouchLayout.Mode.ReplaceClosed ? SpellCount + 4 : Mode == BattleTouchLayout.Mode.ReplaceOpen ? SpellCount + 5 : SpellCount + 7;
                Rect[] activeRects = new Rect[activeCount];
                activeRects[0] = Leave; activeRects[1] = Energy;
                for (int spellIndex = 0; spellIndex < SpellCount; spellIndex++) activeRects[spellIndex + 2] = Spells[spellIndex];
                if (Mode == BattleTouchLayout.Mode.TutorialClosed)
                {
                    activeRects[SpellCount + 2] = ContinueCell;
                }
                else if (Mode == BattleTouchLayout.Mode.TutorialOpen || Mode == BattleTouchLayout.Mode.NormalOpen)
                {
                    int reinforceIndex = SpellCount + 2;
                    activeRects[reinforceIndex] = Reinforce1; activeRects[reinforceIndex + 1] = Reinforce2; activeRects[reinforceIndex + 2] = Reinforce3;
                    activeRects[reinforceIndex + 3] = DoneCell;
                }
                else if (Mode == BattleTouchLayout.Mode.ReplaceClosed)
                {
                    int speedIndex = SpellCount + 2;
                    activeRects[speedIndex] = SpeedPause; activeRects[speedIndex + 1] = Skip;
                }
                else
                {
                    int speedIndex = SpellCount + 2;
                    activeRects[speedIndex] = SpeedPause; activeRects[speedIndex + 1] = Skip;
                    activeRects[speedIndex + 2] = Reinforce1; activeRects[speedIndex + 3] = Reinforce2; activeRects[speedIndex + 4] = Reinforce3;
                }
                return activeRects;
            }
        }

        public static Layout Compute(bool mobile, float screenHeightPx, float dpi, bool combat, int spellCount = 4, bool reinforceOpen = false, bool tutorial = false)
        {
            if (!mobile) return null;
            int clampedSpellCount = Mathf.Clamp(spellCount, 1, 6);      // P2385: a new player has 1 spell slot (up to 4: research FD-01, Avatar level 10, level 20); 5 and 6 stay for the tests that force them
            float size = Mathf.Max(126f, TouchTarget.MinForScreen(mobile, screenHeightPx, dpi));
            const float left = 48f, top = 851f, safeRight = 1872f;
            Rect Cell(int cellIndex, float gap) => new Rect(left + (size + gap) * cellIndex, top, size, size);

            if (!combat)
            {
                float formationGap = SelectGap(11, size, left, safeRight);
                if (formationGap < 0f) return null;
                Mode formationMode = formationGap == 12f ? Mode.Full12 : Mode.Full8;
                Rect handViewport = new Rect(Cell(2, formationGap).x, top, size * 5f + formationGap * 4f, size);
                Rect peekRect = new Rect(Cell(7, formationGap).x, top, 30f, size);
                return new Layout(false, clampedSpellCount, formationGap, formationMode, Cell(0, formationGap), Cell(1, formationGap), handViewport, peekRect, new Rect[6],
                    Cell(2, formationGap), Cell(3, formationGap), Cell(4, formationGap), Cell(5, formationGap), Cell(6, formationGap),
                    Cell(8, formationGap), Cell(9, formationGap), Cell(10, formationGap), default, default, default, default, default, default, default);
            }

            if (tutorial && !reinforceOpen)
            {
                int tutorialClosedCellCount = clampedSpellCount + 3;
                float tutorialClosedGap = SelectGap(tutorialClosedCellCount, size, left, safeRight);
                if (tutorialClosedGap < 0f) return null;
                Rect[] tutorialClosedSpells = new Rect[6];
                for (int tutorialClosedSpellIndex = 0; tutorialClosedSpellIndex < clampedSpellCount; tutorialClosedSpellIndex++) tutorialClosedSpells[tutorialClosedSpellIndex] = Cell(tutorialClosedSpellIndex + 2, tutorialClosedGap);
                Rect tutorialContinueCell = Cell(clampedSpellCount + 2, tutorialClosedGap);
                return new Layout(true, clampedSpellCount, tutorialClosedGap, Mode.TutorialClosed,
                    Cell(0, tutorialClosedGap), Cell(1, tutorialClosedGap), default, default, tutorialClosedSpells,
                    default, default, default, default, default, default, default, default, default, default, tutorialContinueCell, default, default, default, default);
            }

            if (reinforceOpen)
            {
                int progressionCellCount = clampedSpellCount + 6;
                float progressionGap = SelectGap(progressionCellCount, size, left, safeRight);
                if (progressionGap < 0f) return null;
                Rect[] progressionSpells = new Rect[6];
                for (int progressionSpellIndex = 0; progressionSpellIndex < clampedSpellCount; progressionSpellIndex++) progressionSpells[progressionSpellIndex] = Cell(progressionSpellIndex + 2, progressionGap);
                int progressionReinforceIndex = clampedSpellCount + 2;
                Rect progressionReinforce1 = Cell(progressionReinforceIndex, progressionGap);
                Rect progressionReinforce2 = Cell(progressionReinforceIndex + 1, progressionGap);
                Rect progressionReinforce3 = Cell(progressionReinforceIndex + 2, progressionGap);
                Rect progressionDone = Cell(progressionReinforceIndex + 3, progressionGap);
                return new Layout(true, clampedSpellCount, progressionGap, tutorial ? Mode.TutorialOpen : Mode.NormalOpen,
                    Cell(0, progressionGap), Cell(1, progressionGap), default, default, progressionSpells,
                    default, default, default, default, default, default, default, default, default, default, default, progressionDone,
                    progressionReinforce1, progressionReinforce2, progressionReinforce3);
            }

            int fullCellCount = clampedSpellCount + 7;
            float fullGap = SelectGap(fullCellCount, size, left, safeRight);
            Mode selectedMode;
            float selectedGap;
            if (fullGap == 12f) { selectedMode = Mode.Full12; selectedGap = 12f; }
            else if (fullGap == 8f) { selectedMode = Mode.Full8; selectedGap = 8f; }
            else
            {
                if (!Fits(clampedSpellCount + 4, size, 12f, left, safeRight)) return null;
                if (!Fits(clampedSpellCount + 6, size, 12f, left, safeRight) && !Fits(clampedSpellCount + 6, size, 8f, left, safeRight)) return null;
                selectedMode = Mode.ReplaceClosed;
                selectedGap = 12f;
            }

            Rect[] spellRects = new Rect[6];
            for (int spellIndex = 0; spellIndex < clampedSpellCount; spellIndex++) spellRects[spellIndex] = Cell(spellIndex + 2, selectedGap);
            Rect speedRect = default, skipRect = default, reinforceOneRect = default, reinforceTwoRect = default, reinforceThreeRect = default;
            int speedIndex = clampedSpellCount + 2;
            speedRect = Cell(speedIndex, selectedGap); skipRect = Cell(speedIndex + 1, selectedGap);
            if (selectedMode == Mode.Full12 || selectedMode == Mode.Full8)
            {
                reinforceOneRect = Cell(speedIndex + 2, selectedGap); reinforceTwoRect = Cell(speedIndex + 3, selectedGap); reinforceThreeRect = Cell(speedIndex + 4, selectedGap);
            }
            return new Layout(true, clampedSpellCount, selectedGap, selectedMode, Cell(0, selectedGap), Cell(1, selectedGap), default, default, spellRects,
                default, default, default, default, default, default, default, default, speedRect, skipRect, default, default, reinforceOneRect, reinforceTwoRect, reinforceThreeRect);
        }

        private static float SelectGap(int cellCount, float size, float left, float safeRight)
        {
            if (Fits(cellCount, size, 12f, left, safeRight)) return 12f;
            if (Fits(cellCount, size, 8f, left, safeRight)) return 8f;
            return -1f;
        }

        private static bool Fits(int cellCount, float size, float gap, float left, float safeRight) => left + cellCount * size + (cellCount - 1) * gap <= safeRight;
    }
}
