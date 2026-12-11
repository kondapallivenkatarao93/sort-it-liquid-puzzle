using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SortIt.Data;
using SortIt.Generator;
using SortIt.Solver;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    /// <summary>
    /// Non-blocking Unity Editor tool for configuring, running, benchmarking, inspecting,
    /// and exporting procedurally generated liquid-sort puzzles without freezing the Editor.
    /// </summary>
    public sealed class LevelGeneratorDebugWindow : EditorWindow
    {
        private readonly BatchGenerationConfig _config = new BatchGenerationConfig();
        private readonly object _progressLock = new object();

        private CancellationTokenSource _cts;
        private Task<BatchGenerationReport> _runningTask;
        private BatchGenerationProgress _latestProgress;
        private BatchGenerationReport _report;
        private SampleExportSummary _lastExportSummary;

        private double _lastRepaintTime;
        private Vector2 _mainScroll;
        private Vector2 _listScroll;
        private Vector2 _detailScroll;
        private int _selectedItemIndex = -1;
        private int _tierFilterIndex; // 0 = All, 1..5 = Beginner..Expert
        private int _exportSampleLimit = 25;
        private string _statusMessage = "Idle. Configure parameters or launch a 1,000-level async stress test.";

        private static readonly string[] TierFilterLabels =
        {
            "All Tiers",
            "Beginner",
            "Easy",
            "Medium",
            "Hard",
            "Expert"
        };

        public bool IsRunning => _runningTask != null && !_runningTask.IsCompleted;
        public BatchGenerationReport CurrentReport => _report;

        [MenuItem("Sort It/Debug/Level Generator Tool")]
        public static LevelGeneratorDebugWindow OpenWindow()
        {
            var window = GetWindow<LevelGeneratorDebugWindow>("Level Generator Tool");
            window.minSize = new Vector2(880f, 640f);
            window.Show();
            return window;
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            CancelRunningGeneration();
        }

        private void OnEditorUpdate()
        {
            if (_runningTask == null)
                return;

            if (_runningTask.IsCompleted)
            {
                Task<BatchGenerationReport> finishedTask = _runningTask;
                _runningTask = null;
                _cts?.Dispose();
                _cts = null;

                if (finishedTask.IsFaulted)
                {
                    _statusMessage = $"Generation failed: {finishedTask.Exception?.GetBaseException().Message}";
                    Debug.LogError($"[LevelGeneratorDebugWindow] {_statusMessage}");
                }
                else
                {
                    _report = finishedTask.Result;
                    _selectedItemIndex = _report != null && _report.Items.Count > 0 ? 0 : -1;
                    _statusMessage = _report != null && _report.WasCancelled
                        ? $"Cancelled after {_report.Items.Count} completed items ({_report.TotalElapsedMilliseconds:F0} ms)."
                        : $"Completed {_report?.SuccessCount ?? 0}/{_report?.TotalRequested ?? 0} levels ({_report?.VerifiedCount ?? 0} verified) in {_report?.TotalElapsedMilliseconds ?? 0:F0} ms.";
                }

                Repaint();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now - _lastRepaintTime >= 0.05)
            {
                _lastRepaintTime = now;
                Repaint();
            }
        }

        private void OnGUI()
        {
            _mainScroll = EditorGUILayout.BeginScrollView(_mainScroll);

            DrawHeaderSection();
            EditorGUILayout.Space(6);
            DrawConfigurationSection();
            EditorGUILayout.Space(6);
            DrawExecutionAndProgressSection();
            EditorGUILayout.Space(8);

            if (_report != null)
            {
                DrawReportSection();
                EditorGUILayout.Space(8);
                DrawLevelBrowserAndInspector();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawHeaderSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Sort It! — Procedural Level Generator & Solver Stress Tool", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(_statusMessage, EditorStyles.wordWrappedMiniLabel);
            if (_lastExportSummary != null)
            {
                EditorGUILayout.HelpBox(
                    $"Sample Export: {_lastExportSummary.ExportedCount}/{_lastExportSummary.RequestedCount} saved to '{_lastExportSummary.OutputFolder}' (validated={_lastExportSummary.ValidatedCount}, database='{_lastExportSummary.DatabaseAssetPath}').",
                    MessageType.Info);
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawConfigurationSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Generation Configuration", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(IsRunning);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Quick Presets:", GUILayout.Width(100));
            if (GUILayout.Button("1 Sample")) ApplyPreset(1, BatchGenerationMode.CustomSingleProfile);
            if (GUILayout.Button("50 Mixed")) ApplyPreset(50, BatchGenerationMode.BalancedAllTiers);
            if (GUILayout.Button("200 Mixed")) ApplyPreset(200, BatchGenerationMode.BalancedAllTiers);
            if (GUILayout.Button("1,000 Stress Test")) ApplyPreset(1000, BatchGenerationMode.BalancedAllTiers);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            _config.Mode = (BatchGenerationMode)EditorGUILayout.EnumPopup("Batch Mode", _config.Mode);
            _config.LevelCount = Mathf.Clamp(EditorGUILayout.IntField("Level Count", _config.LevelCount), 1, 10000);
            _config.BaseSeed = EditorGUILayout.IntField("Base Deterministic Seed", _config.BaseSeed);
            _config.StartLevelNumber = Mathf.Max(1, EditorGUILayout.IntField("Start Level Number", _config.StartLevelNumber));
            _config.MaxAttemptsPerLevel = Mathf.Clamp(EditorGUILayout.IntField("Max Attempts / Level", _config.MaxAttemptsPerLevel), 1, 500);
            _config.EmptyTubeCount = Mathf.Clamp(EditorGUILayout.IntField("Empty Tubes", _config.EmptyTubeCount), 1, 4);
            _config.TubeCapacity = Mathf.Clamp(EditorGUILayout.IntField("Tube Capacity", _config.TubeCapacity), 2, 8);
            _config.DeduplicateCanonicalStates = EditorGUILayout.Toggle("Reject Duplicate Canonical States", _config.DeduplicateCanonicalStates);
            _config.EnforceTargetDifficultyTier = EditorGUILayout.Toggle("Enforce Target Difficulty Tier", _config.EnforceTargetDifficultyTier);
            _config.VerifyIndependentSolver = EditorGUILayout.Toggle("Run Independent Solver Verification", _config.VerifyIndependentSolver);

            if (_config.Mode == BatchGenerationMode.CustomSingleProfile)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Custom Profile Settings", EditorStyles.miniBoldLabel);
                _config.ColorCount = EditorGUILayout.IntSlider("Colors", _config.ColorCount, 2, 8);
                _config.ScrambleSteps = EditorGUILayout.IntSlider("Scramble Steps", _config.ScrambleSteps, 2, 60);
                _config.MinSolutionLength = Mathf.Max(1, EditorGUILayout.IntField("Min Solution Length", _config.MinSolutionLength));
                _config.MaxSolutionLength = Mathf.Max(_config.MinSolutionLength, EditorGUILayout.IntField("Max Solution Length", _config.MaxSolutionLength));
                _config.TargetDifficulty = (DifficultyTier)EditorGUILayout.EnumPopup("Target Difficulty", _config.TargetDifficulty);
                _config.MinDifficultyScore = EditorGUILayout.Slider("Min Difficulty Score", _config.MinDifficultyScore, 0f, 100f);
                _config.MaxDifficultyScore = EditorGUILayout.Slider("Max Difficulty Score", _config.MaxDifficultyScore, _config.MinDifficultyScore, 100f);
            }

            _config.SolverMaxStates = Mathf.Clamp(EditorGUILayout.IntField("Solver Max Search Nodes", _config.SolverMaxStates), 1000, 500000);
            _config.SolverTimeoutMilliseconds = Mathf.Clamp(EditorGUILayout.IntField("Solver Timeout (ms)", _config.SolverTimeoutMilliseconds), 100, 10000);

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
        }

        private void DrawExecutionAndProgressSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(IsRunning);
            if (GUILayout.Button("Start Non-Blocking Generation", GUILayout.Height(30)))
            {
                StartAsyncGeneration();
            }
            if (GUILayout.Button("Save 25 Validated Sample SOs", GUILayout.Height(30)))
            {
                _lastExportSummary = SampleLevelCollectionExporter.GenerateAndExportBalancedSamples(5, _config.BaseSeed);
                _statusMessage = $"Saved {_lastExportSummary.ExportedCount} validated ScriptableObject sample levels.";
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!IsRunning);
            if (GUILayout.Button("Cancel", GUILayout.Width(100), GUILayout.Height(30)))
            {
                CancelRunningGeneration();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();

            BatchGenerationProgress prog;
            lock (_progressLock)
            {
                prog = _latestProgress;
            }

            float ratio = 0f;
            string barText = IsRunning ? "Starting worker thread..." : (_report != null ? "Generation complete" : "Ready");
            if (IsRunning && prog != null && prog.TotalRequested > 0)
            {
                ratio = Mathf.Clamp01((float)prog.ProcessedCount / prog.TotalRequested);
                barText = $"{prog.ProcessedCount}/{prog.TotalRequested} | ok={prog.SuccessCount} | verified={prog.VerifiedCount} | {prog.ElapsedMilliseconds / 1000.0:F1}s";
            }
            else if (_report != null)
            {
                ratio = 1f;
                barText = $"{_report.SuccessCount}/{_report.TotalRequested} ({_report.SuccessRatePercent:F1}%) | verified={_report.VerifiedCount} | {_report.TotalElapsedMilliseconds / 1000.0:F2}s";
            }

            Rect rect = EditorGUILayout.GetControlRect(false, 20f);
            EditorGUI.ProgressBar(rect, ratio, barText);

            EditorGUILayout.EndVertical();
        }

        private void DrawReportSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Generation & Solver Statistics Report", EditorStyles.boldLabel);
            if (GUILayout.Button("Copy Report Markdown", GUILayout.Width(160)))
            {
                EditorGUIUtility.systemCopyBuffer = FormatReportMarkdown(_report);
                _statusMessage = "Copied Markdown report to clipboard.";
            }
            EditorGUI.BeginDisabledGroup(_report.Items.Count == 0);
            _exportSampleLimit = Mathf.Clamp(EditorGUILayout.IntField(_exportSampleLimit, GUILayout.Width(45)), 1, 200);
            if (GUILayout.Button("Export Batch Samples", GUILayout.Width(140)))
            {
                _lastExportSummary = SampleLevelCollectionExporter.ExportItems(_report.Items, SampleLevelCollectionExporter.DefaultSampleFolder, _exportSampleLimit);
                _statusMessage = $"Exported {_lastExportSummary.ExportedCount} samples to '{_lastExportSummary.OutputFolder}'.";
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            DrawMetricColumn("Throughput & Reliability", new[]
            {
                $"Requested: {_report.TotalRequested}",
                $"Succeeded: {_report.SuccessCount} ({_report.SuccessRatePercent:F2}%)",
                $"Verified: {_report.VerifiedCount}/{_report.SuccessCount}",
                $"Failed: {_report.FailureCount}",
                $"Total Attempts: {_report.TotalAttempts}",
                $"Wall Time: {_report.TotalElapsedMilliseconds:F1} ms"
            });

            DrawMetricColumn("Rejections Breakdown", new[]
            {
                $"Total Rejections: {_report.TotalRejections}",
                $"Already Solved: {_report.RejectedAlreadySolved}",
                $"Trivial Boards: {_report.RejectedTrivial}",
                $"Invalid Config/Rules: {_report.RejectedInvalid}",
                $"Canonical Duplicates: {_report.RejectedDuplicate}",
                $"Out of Move Range: {_report.RejectedOutOfDifficultyRange}",
                $"Unsolvable / Timeout: {_report.RejectedUnsolvableOrTimeout}",
                $"Tier Mismatch: {_report.RejectedTierMismatch}"
            });

            DrawMetricColumn("Timing & Solver Telemetry", new[]
            {
                $"Avg Gen Time: {_report.AverageGenerationMilliseconds:F3} ms",
                $"Max Gen Time: {_report.MaxGenerationMilliseconds:F3} ms",
                $"Avg Solver Time: {_report.AverageSolverMilliseconds:F3} ms",
                $"Max Solver Time: {_report.MaxSolverMilliseconds:F3} ms",
                $"Solution Moves (Min/Avg/Max): {_report.MinSolutionLength} / {_report.AverageSolutionLength:F2} / {_report.MaxSolutionLength}",
                $"Avg Search Nodes: {_report.AverageStatesExplored:F1}",
                $"Avg Branching Factor: {_report.AverageBranchingFactor:F2}"
            });
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Per-Tier Summary", EditorStyles.miniBoldLabel);
            foreach (var kvp in _report.TierStats)
            {
                TierBatchStats s = kvp.Value;
                if (s.Requested == 0) continue;
                EditorGUILayout.LabelField(
                    $"  {DifficultyEvaluation.GetTierDisplayName(s.Tier),-10} | ok {s.Succeeded}/{s.Requested} | avgScore={s.AverageScore:F1} | avgMoves={s.AverageMoves:F1} | avgSolver={s.AverageSolverMs:F2} ms",
                    EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawLevelBrowserAndInspector()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Generated Levels Browser ({_report.Items.Count})", EditorStyles.boldLabel);
            _tierFilterIndex = EditorGUILayout.Popup("Filter Tier", _tierFilterIndex, TierFilterLabels, GUILayout.Width(240));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();

            // Left pane: scrollable level list
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Width(360), GUILayout.Height(260));
            for (int i = 0; i < _report.Items.Count; i++)
            {
                BatchGenerationItemResult item = _report.Items[i];
                if (_tierFilterIndex > 0 && (int)item.EstimatedTier != (_tierFilterIndex - 1))
                    continue;

                bool selected = i == _selectedItemIndex;
                GUIStyle style = selected ? EditorStyles.selectionRect : EditorStyles.miniButton;
                string label = $"#{item.LevelNumber:D4} | {DifficultyEvaluation.GetTierDisplayName(item.EstimatedTier)} | C:{item.ColorCount} M:{item.OptimalMoves} | S:{item.DifficultyScore:F0} {(item.VerificationPassed ? "[OK]" : "[FAIL]")}";
                if (GUILayout.Button(label, style))
                {
                    _selectedItemIndex = i;
                }
            }
            EditorGUILayout.EndScrollView();

            // Right pane: tube preview + solver statistics
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll, GUILayout.Height(260));
            if (_selectedItemIndex >= 0 && _selectedItemIndex < _report.Items.Count)
            {
                BatchGenerationItemResult sel = _report.Items[_selectedItemIndex];
                EditorGUILayout.LabelField(
                    $"Level #{sel.LevelNumber} (Seed {sel.Seed}) — {DifficultyEvaluation.GetTierDisplayName(sel.EstimatedTier)} | Score {sel.DifficultyScore:F1}/100",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    $"Colors: {sel.ColorCount} | Empty: {sel.EmptyTubeCount} | Cap: {sel.TubeCapacity} | Partial Tubes: {sel.PartiallyFilledTubes} | Optimal Moves: {sel.OptimalMoves}",
                    EditorStyles.miniLabel);
                EditorGUILayout.LabelField(
                    $"Gen: {sel.GenerationMilliseconds:F2} ms | Solver: {sel.SolverMilliseconds:F2} ms | Nodes: {sel.StatesExplored} | Avg Branch: {sel.AverageBranchingFactor:F2} | Verified: {sel.VerificationPassed}",
                    EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(sel.VerificationError))
                    EditorGUILayout.HelpBox(sel.VerificationError, MessageType.Error);

                EditorGUILayout.Space(4);
                DrawTubesVisualPreview(sel.StartingState);
                EditorGUILayout.Space(4);

                if (sel.SolverResult != null && sel.SolverResult.SolutionMoves != null)
                {
                    var sb = new StringBuilder();
                    for (int m = 0; m < sel.SolverResult.SolutionMoves.Count; m++)
                    {
                        PuzzleMove mv = sel.SolverResult.SolutionMoves[m];
                        if (m > 0) sb.Append("  ->  ");
                        sb.Append($"{mv.SourceIndex}->{mv.DestinationIndex}");
                    }
                    EditorGUILayout.LabelField("Solution Path:", EditorStyles.miniBoldLabel);
                    EditorGUILayout.SelectableLabel(sb.ToString(), EditorStyles.textArea, GUILayout.Height(46));
                }
            }
            else
            {
                EditorGUILayout.LabelField("Select a generated level on the left to inspect its tubes and solution.");
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private static void DrawTubesVisualPreview(PuzzleState state)
        {
            if (state == null || state.Tubes == null)
                return;

            EditorGUILayout.BeginHorizontal();
            for (int t = 0; t < state.Tubes.Count; t++)
            {
                TubeData tube = state.Tubes[t];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(48));
                EditorGUILayout.LabelField($"T{t}", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(42));
                for (int u = tube.Capacity - 1; u >= 0; u--)
                {
                    Color cellColor = new Color(0.18f, 0.19f, 0.23f, 1f);
                    string code = "--";
                    if (u < tube.FillCount)
                    {
                        LiquidColor c = tube.GetUnitAt(u);
                        cellColor = LiquidPaletteConfig.GetDefaultEntry(c).baseColor;
                        code = c.ToString().Substring(0, Math.Min(2, c.ToString().Length));
                    }

                    Rect r = EditorGUILayout.GetControlRect(false, 16f, GUILayout.Width(42));
                    EditorGUI.DrawRect(r, cellColor);
                    GUI.Label(r, code, EditorStyles.centeredGreyMiniLabel);
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndHorizontal();
        }

        private static void DrawMetricColumn(string title, string[] lines)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.MinWidth(240));
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            for (int i = 0; i < lines.Length; i++)
                EditorGUILayout.LabelField(lines[i], EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        private void ApplyPreset(int count, BatchGenerationMode mode)
        {
            _config.LevelCount = count;
            _config.Mode = mode;
        }

        public void StartAsyncGeneration()
        {
            CancelRunningGeneration();

            var snapshotConfig = JsonUtility.FromJson<BatchGenerationConfig>(JsonUtility.ToJson(_config));
            _cts = new CancellationTokenSource();
            lock (_progressLock)
            {
                _latestProgress = new BatchGenerationProgress
                {
                    ProcessedCount = 0,
                    TotalRequested = snapshotConfig.LevelCount
                };
            }

            _statusMessage = $"Running async generation ({snapshotConfig.LevelCount} levels) in background worker thread...";
            IProgress<BatchGenerationProgress> progress = new Progress<BatchGenerationProgress>(p =>
            {
                lock (_progressLock)
                {
                    _latestProgress = p;
                }
            });

            var batchGen = new BatchLevelGenerator();
            _runningTask = batchGen.GenerateBatchAsync(snapshotConfig, _cts.Token, progress);
            Repaint();
        }

        public void CancelRunningGeneration()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
                _cts.Cancel();
        }

        public static string FormatReportMarkdown(BatchGenerationReport report)
        {
            if (report == null) return string.Empty;
            var sb = new StringBuilder();
            sb.AppendLine("## Procedural Level Generation Report");
            sb.AppendLine($"- **Requested:** {report.TotalRequested}");
            sb.AppendLine($"- **Succeeded:** {report.SuccessCount} ({report.SuccessRatePercent:F2}%)");
            sb.AppendLine($"- **Verified:** {report.VerifiedCount}/{report.SuccessCount}");
            sb.AppendLine($"- **Failed:** {report.FailureCount}");
            sb.AppendLine($"- **Total Attempts:** {report.TotalAttempts}");
            sb.AppendLine($"- **Total Rejections:** {report.TotalRejections} (AlreadySolved={report.RejectedAlreadySolved}, Trivial={report.RejectedTrivial}, Invalid={report.RejectedInvalid}, Duplicate={report.RejectedDuplicate}, OutOfRange={report.RejectedOutOfDifficultyRange}, UnsolvableOrTimeout={report.RejectedUnsolvableOrTimeout}, TierMismatch={report.RejectedTierMismatch})");
            sb.AppendLine($"- **Total Wall Time:** {report.TotalElapsedMilliseconds:F1} ms");
            sb.AppendLine($"- **Avg Generation Time:** {report.AverageGenerationMilliseconds:F3} ms (Max: {report.MaxGenerationMilliseconds:F3} ms)");
            sb.AppendLine($"- **Avg Solver Time:** {report.AverageSolverMilliseconds:F3} ms (Max: {report.MaxSolverMilliseconds:F3} ms)");
            sb.AppendLine($"- **Solution Length:** Min={report.MinSolutionLength}, Avg={report.AverageSolutionLength:F2}, Max={report.MaxSolutionLength}");
            sb.AppendLine($"- **Avg Search Nodes:** {report.AverageStatesExplored:F1} | **Avg Branching Factor:** {report.AverageBranchingFactor:F2}");
            return sb.ToString();
        }
    }
}
