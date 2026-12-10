using UnityEngine;

namespace SpaceVR
{
    public static partial class HapticFeedbackManager
    {
        // =========================================================================
        // ГЕНЕРАТОРЫ 40-МОТОРНЫХ ПАТТЕРНОВ ДЛЯ 8 ИВЕНТОВ
        // Front: индексы 0..19 (row 0..4 * 4 + col 0..3)
        // Back:  индексы 20..39 (20 + row 0..4 * 4 + col 0..3)
        // =========================================================================

        private static void SetMotor(int[] m, bool back, int row, int col, int val)
        {
            if (row < 0 || row > 4 || col < 0 || col > 3) return;
            int idx = (back ? 20 : 0) + row * 4 + col;
            if (val > m[idx]) m[idx] = Mathf.Clamp(val, 0, 100);
        }

        private static void SetRow(int[] m, bool front, bool back, int row, int val)
        {
            for (int c = 0; c < 4; c++)
            {
                if (front) SetMotor(m, false, row, c, val);
                if (back) SetMotor(m, true, row, c, val);
            }
        }

        private static MotorStep[] BuildCollisionPattern(Vector3 dir)
        {
            int centerRow = Mathf.Clamp(Mathf.RoundToInt(2f - dir.y * 2f), 0, 4);
            bool sideHit = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            bool backHit = !sideHit && dir.z < 0f;
            bool leftHit = sideHit && dir.x < 0f;

            var f1 = new int[VestMotorCount];
            var f2 = new int[VestMotorCount];
            var f3 = new int[VestMotorCount];

            if (sideHit)
            {
                int colF = leftHit ? 0 : 3;
                int colB = leftHit ? 3 : 0; // на спине лево/право зеркально относительно вида со спины
                int colF2 = leftHit ? 1 : 2;
                int colB2 = leftHit ? 2 : 1;
                for (int r = centerRow - 1; r <= centerRow + 1; r++)
                {
                    SetMotor(f1, false, r, colF, 100);
                    SetMotor(f1, true, r, colB, 100);
                    SetMotor(f2, false, r, colF2, 65);
                    SetMotor(f2, true, r, colB2, 65);
                }
                for (int r = 0; r < 5; r++)
                {
                    SetMotor(f3, false, r, colF, 28);
                    SetMotor(f3, true, r, colB, 28);
                }
            }
            else
            {
                for (int r = centerRow - 1; r <= centerRow + 1; r++)
                    for (int c = 1; c <= 2; c++)
                        SetMotor(f1, backHit, r, c, 100);

                for (int r = centerRow - 2; r <= centerRow + 2; r++)
                    for (int c = 0; c < 4; c++)
                        SetMotor(f2, backHit, r, c, 60);

                for (int r = 0; r < 5; r++)
                {
                    SetMotor(f3, backHit, r, 0, 25);
                    SetMotor(f3, backHit, r, 3, 25);
                }
            }

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 110 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 110 }
            };
        }

        private static MotorStep[] BuildBoostPattern()
        {
            var f1 = new int[VestMotorCount];
            SetRow(f1, false, true, 4, 95);
            SetRow(f1, false, true, 3, 85);

            var f2 = new int[VestMotorCount];
            SetRow(f2, false, true, 2, 95);
            SetRow(f2, false, true, 1, 90);
            SetMotor(f2, false, 2, 1, 35); SetMotor(f2, false, 2, 2, 35);

            var f3 = new int[VestMotorCount];
            SetRow(f3, false, true, 0, 85);
            SetRow(f3, false, true, 1, 70);
            SetRow(f3, true, false, 3, 40);

            var f4 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++) SetRow(f4, false, true, r, 28);

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 120 },
                new MotorStep { Motors = f2, DurationMs = 140 },
                new MotorStep { Motors = f3, DurationMs = 150 },
                new MotorStep { Motors = f4, DurationMs = 150 }
            };
        }

        private static MotorStep[] BuildOverheatPattern()
        {
            var f1 = new int[VestMotorCount];
            SetMotor(f1, false, 1, 1, 95); SetMotor(f1, false, 1, 2, 95);
            SetMotor(f1, false, 2, 1, 95); SetMotor(f1, false, 2, 2, 95);
            SetMotor(f1, true, 1, 1, 55); SetMotor(f1, true, 1, 2, 55);

            var f2 = new int[VestMotorCount];
            SetMotor(f2, false, 2, 1, 15); SetMotor(f2, false, 2, 2, 15);

            var f3 = new int[VestMotorCount];
            for (int r = 1; r <= 3; r++)
                for (int c = 0; c < 4; c++)
                    SetMotor(f3, false, r, c, (c == 1 || c == 2) ? 100 : 60);
            SetMotor(f3, true, 1, 1, 65); SetMotor(f3, true, 1, 2, 65);
            SetMotor(f3, true, 2, 1, 65); SetMotor(f3, true, 2, 2, 65);

            var f4 = new int[VestMotorCount];
            SetMotor(f4, false, 1, 1, 25); SetMotor(f4, false, 1, 2, 25);
            SetMotor(f4, false, 2, 1, 25); SetMotor(f4, false, 2, 2, 25);

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 120 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 160 },
                new MotorStep { Motors = f4, DurationMs = 180 }
            };
        }

        private static MotorStep[] BuildCoolantPattern()
        {
            var steps = new MotorStep[5];
            for (int r = 0; r < 5; r++)
            {
                var frame = new int[VestMotorCount];
                SetRow(frame, true, true, r, 85);
                if (r > 0) SetRow(frame, true, true, r - 1, 38);
                steps[r] = new MotorStep { Motors = frame, DurationMs = 120 };
            }
            return steps;
        }

        private static MotorStep[] BuildTractorPattern()
        {
            var steps = new MotorStep[6];
            for (int s = 0; s < 5; s++)
            {
                int r = 4 - s;
                var frame = new int[VestMotorCount];
                int cA = s % 4;
                int cB = (s + 1) % 4;
                SetRow(frame, true, true, r, 45);
                SetMotor(frame, false, r, cA, 90);
                SetMotor(frame, false, r, cB, 90);
                SetMotor(frame, true, r, 3 - cA, 90);
                SetMotor(frame, true, r, 3 - cB, 90);
                steps[s] = new MotorStep { Motors = frame, DurationMs = 140 };
            }
            var endFrame = new int[VestMotorCount];
            SetRow(endFrame, true, true, 0, 55);
            SetMotor(endFrame, false, 1, 0, 45); SetMotor(endFrame, false, 1, 3, 45);
            SetMotor(endFrame, true, 1, 0, 45); SetMotor(endFrame, true, 1, 3, 45);
            steps[5] = new MotorStep { Motors = endFrame, DurationMs = 180 };
            return steps;
        }

        private static MotorStep[] BuildTouchdownPattern()
        {
            var f1 = new int[VestMotorCount];
            SetRow(f1, true, true, 4, 90);
            SetRow(f1, true, true, 3, 75);

            var f2 = new int[VestMotorCount];
            SetRow(f2, true, true, 2, 48);

            var f3 = new int[VestMotorCount];
            for (int r = 2; r <= 4; r++)
            {
                SetMotor(f3, false, r, 0, 30); SetMotor(f3, false, r, 3, 30);
                SetMotor(f3, true, r, 0, 30); SetMotor(f3, true, r, 3, 30);
            }

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 110 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 120 }
            };
        }

        private static MotorStep[] BuildDestroyedPattern()
        {
            var f1 = new int[VestMotorCount];
            for (int r = 1; r <= 3; r++)
                for (int c = 1; c <= 2; c++)
                {
                    SetMotor(f1, false, r, c, 100);
                    SetMotor(f1, true, r, c, 100);
                }

            var f2 = new int[VestMotorCount];
            for (int i = 0; i < VestMotorCount; i++) f2[i] = 100;

            var f3 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 4; c++)
                {
                    bool edge = r == 0 || r == 4 || c == 0 || c == 3;
                    SetMotor(f3, false, r, c, edge ? 85 : 40);
                    SetMotor(f3, true, r, c, edge ? 85 : 40);
                }

            var f4 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 4; c++)
                    if ((r + c) % 2 == 0)
                    {
                        SetMotor(f4, false, r, c, 55);
                        SetMotor(f4, true, r, c, 55);
                    }

            var f5 = new int[VestMotorCount];
            for (int i = 0; i < VestMotorCount; i++) f5[i] = 22;

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 140 },
                new MotorStep { Motors = f2, DurationMs = 180 },
                new MotorStep { Motors = f3, DurationMs = 200 },
                new MotorStep { Motors = f4, DurationMs = 200 },
                new MotorStep { Motors = f5, DurationMs = 220 }
            };
        }

        private static MotorStep[] BuildDataCollectedPattern()
        {
            var steps = new MotorStep[5];
            for (int s = 0; s < 5; s++)
            {
                int r = 4 - s;
                var frame = new int[VestMotorCount];
                SetMotor(frame, false, r, 1, 90);
                SetMotor(frame, false, r, 2, 90);
                SetMotor(frame, true, r, 1, 65);
                SetMotor(frame, true, r, 2, 65);
                if (r == 0)
                {
                    SetRow(frame, true, false, 0, 75);
                }
                steps[s] = new MotorStep { Motors = frame, DurationMs = 110 };
            }
            return steps;
        }

        private static MotorStep[] BuildHardBrakePattern()
        {
            // Давление ремней безопасности по груди и плечам при резком реверс-торможении
            var f1 = new int[VestMotorCount];
            SetRow(f1, true, false, 0, 95);
            SetRow(f1, true, false, 1, 90);
            SetRow(f1, true, false, 2, 80);
            SetRow(f1, false, true, 0, 30);

            var f2 = new int[VestMotorCount];
            SetRow(f2, true, false, 1, 65);
            SetRow(f2, true, false, 2, 60);
            SetRow(f2, true, false, 3, 55);
            SetRow(f2, false, true, 1, 20);

            var f3 = new int[VestMotorCount];
            SetRow(f3, true, false, 2, 30);
            SetRow(f3, true, false, 3, 25);

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 115 },
                new MotorStep { Motors = f2, DurationMs = 130 },
                new MotorStep { Motors = f3, DurationMs = 120 }
            };
        }

        private static MotorStep[] BuildRingPassPattern()
        {
            // Быстрая круговая волна по периметру жилета (пролёт энергетического кольца / материализация)
            var steps = new MotorStep[4];
            int[] rows = { 0, 1, 3, 4 };
            int[] vals = { 85, 92, 78, 52 };
            for (int i = 0; i < 4; i++)
            {
                var frame = new int[VestMotorCount];
                int r = rows[i];
                SetRow(frame, true, true, r, vals[i]);
                if (i == 1 || i == 2)
                {
                    SetMotor(frame, false, 2, 0, 65); SetMotor(frame, false, 2, 3, 65);
                    SetMotor(frame, true, 2, 0, 65); SetMotor(frame, true, 2, 3, 65);
                }
                steps[i] = new MotorStep { Motors = frame, DurationMs = 95 };
            }
            return steps;
        }

        public static HapticMotorFrame[] BuildDefaultFramesForBake(string eventKey)
        {
            MotorStep[] steps = eventKey switch
            {
                CollisionImpactEvent => BuildCollisionPattern(Vector3.forward),
                BoostIgnitionEvent => BuildBoostPattern(),
                ReactorOverheatEvent => BuildOverheatPattern(),
                CoolantPurgeEvent => BuildCoolantPattern(),
                TractorBeamDockingEvent => BuildTractorPattern(),
                DockingTouchdownEvent => BuildTouchdownPattern(),
                ShipDestroyedEvent => BuildDestroyedPattern(),
                DataCollectedEvent => BuildDataCollectedPattern(),
                HardBrakeEvent => BuildHardBrakePattern(),
                RingPassEvent => BuildRingPassPattern(),
                _ => null
            };
            if (steps == null) return System.Array.Empty<HapticMotorFrame>();
            var frames = new HapticMotorFrame[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                var copy = new int[VestMotorCount];
                if (steps[i].Motors != null)
                    System.Array.Copy(steps[i].Motors, copy, Mathf.Min(VestMotorCount, steps[i].Motors.Length));
                frames[i] = new HapticMotorFrame
                {
                    durationMs = steps[i].DurationMs,
                    motors = copy
                };
            }
            return frames;
        }
    }
}
