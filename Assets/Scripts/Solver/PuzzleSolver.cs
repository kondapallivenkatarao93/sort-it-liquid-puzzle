using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SortIt.Data;
using SortIt.Puzzle;

namespace SortIt.Solver
{
    /// <summary>
    /// Deterministic puzzle solver supporting BFS, A*, and IDA* with canonical state hashing,
    /// safe pruning, cancellation, search limits, and non-blocking async execution.
    /// </summary>
    public sealed class PuzzleSolver
    {
        private sealed class SearchNode
        {
            public readonly PuzzleState State;
            public readonly SearchNode Parent;
            public readonly PuzzleMove MoveFromParent;
            public readonly int G;
            public readonly float F;
            public readonly int Heuristic;

            public SearchNode(PuzzleState state, SearchNode parent, PuzzleMove moveFromParent, int g, int heuristic, float f)
            {
                State = state;
                Parent = parent;
                MoveFromParent = moveFromParent;
                G = g;
                Heuristic = heuristic;
                F = f;
            }
        }

        private sealed class MinHeap
        {
            private readonly List<SearchNode> _items = new List<SearchNode>(256);
            public int Count => _items.Count;

            public void Push(SearchNode node)
            {
                _items.Add(node);
                int idx = _items.Count - 1;
                while (idx > 0)
                {
                    int parent = (idx - 1) >> 1;
                    if (Compare(_items[idx], _items[parent]) >= 0)
                        break;
                    (_items[idx], _items[parent]) = (_items[parent], _items[idx]);
                    idx = parent;
                }
            }

            public SearchNode Pop()
            {
                int last = _items.Count - 1;
                SearchNode root = _items[0];
                _items[0] = _items[last];
                _items.RemoveAt(last);

                int idx = 0;
                int count = _items.Count;
                while (true)
                {
                    int left = (idx << 1) + 1;
                    if (left >= count) break;
                    int right = left + 1;
                    int smallest = (right < count && Compare(_items[right], _items[left]) < 0) ? right : left;
                    if (Compare(_items[idx], _items[smallest]) <= 0)
                        break;
                    (_items[idx], _items[smallest]) = (_items[smallest], _items[idx]);
                    idx = smallest;
                }
                return root;
            }

            private static int Compare(SearchNode a, SearchNode b)
            {
                int fCmp = a.F.CompareTo(b.F);
                if (fCmp != 0) return fCmp;
                int hCmp = a.Heuristic.CompareTo(b.Heuristic);
                if (hCmp != 0) return hCmp;
                return a.G.CompareTo(b.G);
            }
        }

        public SolverResult Solve(PuzzleState initialState, SolverOptions options = null, CancellationToken cancellationToken = default)
        {
            if (initialState == null)
                throw new ArgumentNullException(nameof(initialState));

            options ??= SolverOptions.Default;
            PuzzleState rootState = initialState.Clone();
            rootState.MoveCount = 0;

            var sw = Stopwatch.StartNew();
            var stats = new SolverStatistics();

            int initialMovesCount = CountInitialLegalMoves(rootState);
            stats.InitialLegalMoves = initialMovesCount;

            if (PuzzleRules.IsSolved(rootState))
            {
                sw.Stop();
                stats.AlgorithmUsed = SelectAlgorithm(rootState, options);
                stats.Status = SolverStatus.Solved;
                stats.ElapsedMilliseconds = sw.Elapsed.TotalMilliseconds;
                stats.SolutionLength = 0;
                return new SolverResult(SolverStatus.Solved, Array.Empty<PuzzleMove>(), stats);
            }

            SolverAlgorithm algorithm = SelectAlgorithm(rootState, options);
            stats.AlgorithmUsed = algorithm;

            SolverResult result = algorithm switch
            {
                SolverAlgorithm.BFS => SolveBfs(rootState, options, stats, sw, cancellationToken),
                SolverAlgorithm.IDAStar => SolveIdaStar(rootState, options, stats, sw, cancellationToken),
                _ => SolveAStar(rootState, options, stats, sw, cancellationToken)
            };

            sw.Stop();
            result.Statistics.ElapsedMilliseconds = sw.Elapsed.TotalMilliseconds;
            result.Statistics.Status = result.Status;
            result.Statistics.SolutionLength = result.SolutionLength;
            return result;
        }

        public Task<SolverResult> SolveAsync(PuzzleState initialState, SolverOptions options = null, CancellationToken cancellationToken = default)
        {
            if (initialState == null)
                throw new ArgumentNullException(nameof(initialState));

            options ??= SolverOptions.Default;
            PuzzleState snapshot = initialState.Clone();

#if UNITY_WEBGL && !UNITY_EDITOR
            return SolveTimeSlicedAsync(snapshot, options, cancellationToken);
#else
            return Task.Run(() => Solve(snapshot, options, cancellationToken), cancellationToken);
#endif
        }

        private async Task<SolverResult> SolveTimeSlicedAsync(PuzzleState rootState, SolverOptions options, CancellationToken cancellationToken)
        {
            rootState.MoveCount = 0;
            var sw = Stopwatch.StartNew();
            var stats = new SolverStatistics
            {
                InitialLegalMoves = CountInitialLegalMoves(rootState)
            };

            if (PuzzleRules.IsSolved(rootState))
            {
                sw.Stop();
                stats.AlgorithmUsed = SelectAlgorithm(rootState, options);
                stats.Status = SolverStatus.Solved;
                stats.ElapsedMilliseconds = sw.Elapsed.TotalMilliseconds;
                return new SolverResult(SolverStatus.Solved, Array.Empty<PuzzleMove>(), stats);
            }

            SolverAlgorithm algorithm = SelectAlgorithm(rootState, options);
            stats.AlgorithmUsed = algorithm;

            // Time-sliced A* / BFS step loop safe for single-threaded WebGL execution
            var visited = new Dictionary<string, int>(2048);
            var moveBuffer = new List<PuzzleMove>(32);
            string rootKey = GetStateKey(rootState, options.UseCanonicalDeduplication);
            visited[rootKey] = 0;

            int rootH = algorithm == SolverAlgorithm.BFS ? 0 : ComputeAdmissibleHeuristic(rootState);
            var rootNode = new SearchNode(rootState, null, default, 0, rootH, rootH * options.HeuristicWeight);

            var aStarFrontier = algorithm == SolverAlgorithm.BFS ? null : new MinHeap();
            var bfsFrontier = algorithm == SolverAlgorithm.BFS ? new Queue<SearchNode>(256) : null;
            if (aStarFrontier != null) aStarFrontier.Push(rootNode);
            else bfsFrontier.Enqueue(rootNode);

            long totalBranches = 0;
            long sliceStart = sw.ElapsedMilliseconds;
            int sliceBudget = Math.Max(1, options.AsyncTimeSliceMilliseconds);

            while ((aStarFrontier != null ? aStarFrontier.Count : bfsFrontier.Count) > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                    return FinalizeResult(SolverStatus.Cancelled, null, stats, totalBranches, sw);

                if (options.TimeoutMilliseconds > 0 && sw.ElapsedMilliseconds >= options.TimeoutMilliseconds)
                    return FinalizeResult(SolverStatus.TimedOut, null, stats, totalBranches, sw);

                if (options.MaxVisitedStates > 0 && stats.StatesExplored >= options.MaxVisitedStates)
                    return FinalizeResult(SolverStatus.NodeLimitReached, null, stats, totalBranches, sw);

                int frontierSize = aStarFrontier != null ? aStarFrontier.Count : bfsFrontier.Count;
                if (frontierSize > stats.MaxFrontierSize)
                    stats.MaxFrontierSize = frontierSize;

                SearchNode current = aStarFrontier != null ? aStarFrontier.Pop() : bfsFrontier.Dequeue();
                if (aStarFrontier != null)
                {
                    string currentKey = GetStateKey(current.State, options.UseCanonicalDeduplication);
                    if (visited.TryGetValue(currentKey, out int knownBestG) && knownBestG < current.G)
                    {
                        stats.DuplicateStatesPruned++;
                        continue;
                    }
                }
                stats.StatesExplored++;
                if (current.G > stats.MaxDepthReached)
                    stats.MaxDepthReached = current.G;

                if (PuzzleRules.IsSolved(current.State))
                    return FinalizeResult(SolverStatus.Solved, ReconstructPath(current), stats, totalBranches, sw);

                GenerateSearchMoves(current.State, moveBuffer);
                totalBranches += moveBuffer.Count;

                for (int i = 0; i < moveBuffer.Count; i++)
                {
                    PuzzleMove move = moveBuffer[i];
                    PuzzleState childState = current.State.Clone();
                    PuzzleRules.ApplyMoveInPlace(childState, move.SourceIndex, move.DestinationIndex, out PuzzleMove applied);
                    int nextG = current.G + 1;

                    string key = GetStateKey(childState, options.UseCanonicalDeduplication);
                    if (visited.TryGetValue(key, out int prevBestG) && prevBestG <= nextG)
                    {
                        stats.DuplicateStatesPruned++;
                        continue;
                    }

                    visited[key] = nextG;
                    stats.StatesGenerated++;

                    if (algorithm == SolverAlgorithm.BFS && PuzzleRules.IsSolved(childState))
                    {
                        var goalNode = new SearchNode(childState, current, applied, nextG, 0, nextG);
                        return FinalizeResult(SolverStatus.Solved, ReconstructPath(goalNode), stats, totalBranches, sw);
                    }

                    int h = algorithm == SolverAlgorithm.BFS ? 0 : ComputeAdmissibleHeuristic(childState);
                    float f = nextG + h * options.HeuristicWeight;
                    var childNode = new SearchNode(childState, current, applied, nextG, h, f);

                    if (aStarFrontier != null) aStarFrontier.Push(childNode);
                    else bfsFrontier.Enqueue(childNode);
                }

                if (sw.ElapsedMilliseconds - sliceStart >= sliceBudget)
                {
                    await Task.Yield();
                    sliceStart = sw.ElapsedMilliseconds;
                }
            }

            return FinalizeResult(SolverStatus.Unsolvable, null, stats, totalBranches, sw);
        }

        private SolverResult SolveBfs(PuzzleState rootState, SolverOptions options, SolverStatistics stats, Stopwatch sw, CancellationToken ct)
        {
            var visited = new HashSet<string>();
            var queue = new Queue<SearchNode>(256);
            var moveBuffer = new List<PuzzleMove>(32);

            visited.Add(GetStateKey(rootState, options.UseCanonicalDeduplication));
            queue.Enqueue(new SearchNode(rootState, null, default, 0, 0, 0f));
            long totalBranches = 0;

            while (queue.Count > 0)
            {
                if (ct.IsCancellationRequested)
                    return FinalizeResult(SolverStatus.Cancelled, null, stats, totalBranches, sw);
                if (options.TimeoutMilliseconds > 0 && sw.ElapsedMilliseconds >= options.TimeoutMilliseconds)
                    return FinalizeResult(SolverStatus.TimedOut, null, stats, totalBranches, sw);
                if (options.MaxVisitedStates > 0 && stats.StatesExplored >= options.MaxVisitedStates)
                    return FinalizeResult(SolverStatus.NodeLimitReached, null, stats, totalBranches, sw);

                if (queue.Count > stats.MaxFrontierSize)
                    stats.MaxFrontierSize = queue.Count;

                SearchNode current = queue.Dequeue();
                stats.StatesExplored++;
                if (current.G > stats.MaxDepthReached)
                    stats.MaxDepthReached = current.G;

                if (PuzzleRules.IsSolved(current.State))
                    return FinalizeResult(SolverStatus.Solved, ReconstructPath(current), stats, totalBranches, sw);

                GenerateSearchMoves(current.State, moveBuffer);
                totalBranches += moveBuffer.Count;

                for (int i = 0; i < moveBuffer.Count; i++)
                {
                    PuzzleMove move = moveBuffer[i];
                    PuzzleState next = current.State.Clone();
                    PuzzleRules.ApplyMoveInPlace(next, move.SourceIndex, move.DestinationIndex, out PuzzleMove applied);

                    string key = GetStateKey(next, options.UseCanonicalDeduplication);
                    if (!visited.Add(key))
                    {
                        stats.DuplicateStatesPruned++;
                        continue;
                    }

                    stats.StatesGenerated++;
                    var child = new SearchNode(next, current, applied, current.G + 1, 0, current.G + 1);
                    if (PuzzleRules.IsSolved(next))
                        return FinalizeResult(SolverStatus.Solved, ReconstructPath(child), stats, totalBranches, sw);

                    queue.Enqueue(child);
                }
            }

            return FinalizeResult(SolverStatus.Unsolvable, null, stats, totalBranches, sw);
        }

        private SolverResult SolveAStar(PuzzleState rootState, SolverOptions options, SolverStatistics stats, Stopwatch sw, CancellationToken ct)
        {
            var visitedBestG = new Dictionary<string, int>(2048);
            var open = new MinHeap();
            var moveBuffer = new List<PuzzleMove>(32);

            int rootH = ComputeAdmissibleHeuristic(rootState);
            visitedBestG[GetStateKey(rootState, options.UseCanonicalDeduplication)] = 0;
            open.Push(new SearchNode(rootState, null, default, 0, rootH, rootH * options.HeuristicWeight));
            long totalBranches = 0;

            while (open.Count > 0)
            {
                if (ct.IsCancellationRequested)
                    return FinalizeResult(SolverStatus.Cancelled, null, stats, totalBranches, sw);
                if (options.TimeoutMilliseconds > 0 && sw.ElapsedMilliseconds >= options.TimeoutMilliseconds)
                    return FinalizeResult(SolverStatus.TimedOut, null, stats, totalBranches, sw);
                if (options.MaxVisitedStates > 0 && stats.StatesExplored >= options.MaxVisitedStates)
                    return FinalizeResult(SolverStatus.NodeLimitReached, null, stats, totalBranches, sw);

                if (open.Count > stats.MaxFrontierSize)
                    stats.MaxFrontierSize = open.Count;

                SearchNode current = open.Pop();
                string currentKey = GetStateKey(current.State, options.UseCanonicalDeduplication);
                if (visitedBestG.TryGetValue(currentKey, out int knownBest) && knownBest < current.G)
                {
                    stats.DuplicateStatesPruned++;
                    continue;
                }

                stats.StatesExplored++;
                if (current.G > stats.MaxDepthReached)
                    stats.MaxDepthReached = current.G;

                if (PuzzleRules.IsSolved(current.State))
                    return FinalizeResult(SolverStatus.Solved, ReconstructPath(current), stats, totalBranches, sw);

                GenerateSearchMoves(current.State, moveBuffer);
                totalBranches += moveBuffer.Count;

                for (int i = 0; i < moveBuffer.Count; i++)
                {
                    PuzzleMove move = moveBuffer[i];
                    PuzzleState next = current.State.Clone();
                    PuzzleRules.ApplyMoveInPlace(next, move.SourceIndex, move.DestinationIndex, out PuzzleMove applied);
                    int nextG = current.G + 1;

                    string key = GetStateKey(next, options.UseCanonicalDeduplication);
                    if (visitedBestG.TryGetValue(key, out int prevG) && prevG <= nextG)
                    {
                        stats.DuplicateStatesPruned++;
                        continue;
                    }

                    visitedBestG[key] = nextG;
                    stats.StatesGenerated++;

                    int h = ComputeAdmissibleHeuristic(next);
                    float f = nextG + h * options.HeuristicWeight;
                    open.Push(new SearchNode(next, current, applied, nextG, h, f));
                }
            }

            return FinalizeResult(SolverStatus.Unsolvable, null, stats, totalBranches, sw);
        }

        private SolverResult SolveIdaStar(PuzzleState rootState, SolverOptions options, SolverStatistics stats, Stopwatch sw, CancellationToken ct)
        {
            float weight = Math.Max(0f, options.HeuristicWeight);
            int threshold = (int)Math.Ceiling(ComputeAdmissibleHeuristic(rootState) * weight);
            var path = new List<PuzzleMove>(64);
            string rootKey = GetStateKey(rootState, options.UseCanonicalDeduplication);
            var pathDepths = new Dictionary<string, int>(64) { { rootKey, 0 } };
            var transposition = new Dictionary<string, int>(2048);
            var depthMoveBuffers = new List<List<PuzzleMove>>(64);
            long totalBranches = 0;

            while (true)
            {
                transposition.Clear();
                int nextThreshold = IdaSearch(
                    rootState,
                    0,
                    threshold,
                    options,
                    weight,
                    stats,
                    sw,
                    ct,
                    path,
                    pathDepths,
                    transposition,
                    depthMoveBuffers,
                    ref totalBranches,
                    out SolverStatus abortStatus,
                    out _);

                if (abortStatus == SolverStatus.Solved)
                    return FinalizeResult(SolverStatus.Solved, path.ToArray(), stats, totalBranches, sw);
                if (abortStatus != SolverStatus.Unsolvable)
                    return FinalizeResult(abortStatus, null, stats, totalBranches, sw);
                if (nextThreshold == int.MaxValue)
                    return FinalizeResult(SolverStatus.Unsolvable, null, stats, totalBranches, sw);

                threshold = nextThreshold;
            }
        }

        private int IdaSearch(
            PuzzleState state,
            int g,
            int threshold,
            SolverOptions options,
            float weight,
            SolverStatistics stats,
            Stopwatch sw,
            CancellationToken ct,
            List<PuzzleMove> path,
            Dictionary<string, int> pathDepths,
            Dictionary<string, int> transposition,
            List<List<PuzzleMove>> depthMoveBuffers,
            ref long totalBranches,
            out SolverStatus status,
            out int minCycleAncestorDepth)
        {
            minCycleAncestorDepth = int.MaxValue;
            if (ct.IsCancellationRequested) { status = SolverStatus.Cancelled; return int.MaxValue; }
            if (options.TimeoutMilliseconds > 0 && sw.ElapsedMilliseconds >= options.TimeoutMilliseconds) { status = SolverStatus.TimedOut; return int.MaxValue; }
            if (options.MaxVisitedStates > 0 && stats.StatesExplored >= options.MaxVisitedStates) { status = SolverStatus.NodeLimitReached; return int.MaxValue; }

            int h = ComputeAdmissibleHeuristic(state);
            int f = g + (int)Math.Ceiling(h * weight);
            if (f > threshold)
            {
                status = SolverStatus.Unsolvable;
                return f;
            }

            stats.StatesExplored++;
            if (g > stats.MaxDepthReached) stats.MaxDepthReached = g;

            if (PuzzleRules.IsSolved(state))
            {
                status = SolverStatus.Solved;
                return f;
            }

            while (depthMoveBuffers.Count <= g)
                depthMoveBuffers.Add(new List<PuzzleMove>(16));
            List<PuzzleMove> moves = depthMoveBuffers[g];
            GenerateSearchMoves(state, moves);
            totalBranches += moves.Count;

            int minExceeded = int.MaxValue;
            for (int i = 0; i < moves.Count; i++)
            {
                PuzzleMove move = moves[i];
                PuzzleState next = state.Clone();
                PuzzleRules.ApplyMoveInPlace(next, move.SourceIndex, move.DestinationIndex, out PuzzleMove applied);
                string key = GetStateKey(next, options.UseCanonicalDeduplication);

                if (pathDepths.TryGetValue(key, out int ancDepth))
                {
                    if (ancDepth < minCycleAncestorDepth)
                        minCycleAncestorDepth = ancDepth;
                    stats.DuplicateStatesPruned++;
                    continue;
                }
                if (transposition.TryGetValue(key, out int bestG) && bestG <= g + 1)
                {
                    stats.DuplicateStatesPruned++;
                    continue;
                }

                bool hadPrevTrans = transposition.TryGetValue(key, out int prevTransG);
                transposition[key] = g + 1;
                stats.StatesGenerated++;

                path.Add(applied);
                pathDepths[key] = g + 1;

                int resultThreshold = IdaSearch(
                    next,
                    g + 1,
                    threshold,
                    options,
                    weight,
                    stats,
                    sw,
                    ct,
                    path,
                    pathDepths,
                    transposition,
                    depthMoveBuffers,
                    ref totalBranches,
                    out SolverStatus childStatus,
                    out int childCycleAncestor);

                if (childStatus == SolverStatus.Solved)
                {
                    status = SolverStatus.Solved;
                    return resultThreshold;
                }
                if (childStatus != SolverStatus.Unsolvable)
                {
                    status = childStatus;
                    return int.MaxValue;
                }

                path.RemoveAt(path.Count - 1);
                pathDepths.Remove(key);

                // Prevent Graph-History Interaction (GHI): undo failed transposition entry if subtree pruned against an ancestor <= g
                if (childCycleAncestor <= g)
                {
                    if (hadPrevTrans)
                        transposition[key] = prevTransG;
                    else
                        transposition.Remove(key);

                    if (childCycleAncestor < minCycleAncestorDepth)
                        minCycleAncestorDepth = childCycleAncestor;
                }

                if (resultThreshold < minExceeded)
                    minExceeded = resultThreshold;
            }

            status = SolverStatus.Unsolvable;
            return minExceeded;
        }

        private static SolverAlgorithm SelectAlgorithm(PuzzleState state, SolverOptions options)
        {
            if (options.Algorithm != SolverAlgorithm.Auto)
                return options.Algorithm;

            int distinctColors = CountDistinctColors(state);
            return distinctColors <= options.BfsColorThreshold ? SolverAlgorithm.BFS : SolverAlgorithm.AStar;
        }

        private static int CountDistinctColors(PuzzleState state)
        {
            int mask = 0;
            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData t = state.GetTube(i);
                for (int u = 0; u < t.FillCount; u++)
                {
                    mask |= 1 << (int)t.GetUnitAt(u);
                }
            }
            int count = 0;
            while (mask != 0)
            {
                count += mask & 1;
                mask >>= 1;
            }
            return count;
        }

        /// <summary>
        /// Provably admissible heuristic: TotalContiguousColorRuns - DistinctColorCount.
        /// Every legal pour reduces TotalContiguousColorRuns by at most 1, and a solved state has runs == distinctColors.
        /// </summary>
        public static int ComputeAdmissibleHeuristic(PuzzleState state)
        {
            int totalRuns = 0;
            int colorMask = 0;

            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData tube = state.GetTube(i);
                int fill = tube.FillCount;
                if (fill == 0)
                    continue;

                LiquidColor prev = LiquidColor.None;
                for (int u = 0; u < fill; u++)
                {
                    LiquidColor c = tube.GetUnitAt(u);
                    colorMask |= 1 << (int)c;
                    if (c != prev)
                    {
                        totalRuns++;
                        prev = c;
                    }
                }
            }

            int distinctColors = 0;
            while (colorMask != 0)
            {
                distinctColors += colorMask & 1;
                colorMask >>= 1;
            }

            return Math.Max(0, totalRuns - distinctColors);
        }

        /// <summary>
        /// Generates legal moves with safe symmetry pruning:
        /// 1. Never pour from an already-solved monochrome-full tube.
        /// 2. Never pour a monochrome partial tube into an empty tube (pure permutation).
        /// 3. Among multiple empty destinations, only consider the first empty tube.
        /// </summary>
        public static void GenerateSearchMoves(PuzzleState state, List<PuzzleMove> results)
        {
            results.Clear();
            int tubeCount = state.TubeCount;
            int firstEmptyIndex = -1;

            for (int i = 0; i < tubeCount; i++)
            {
                if (state.GetTube(i).IsEmpty)
                {
                    firstEmptyIndex = i;
                    break;
                }
            }

            for (int src = 0; src < tubeCount; src++)
            {
                TubeData srcTube = state.GetTube(src);
                if (srcTube.IsEmpty || srcTube.IsSolvedTube())
                    continue;

                bool srcMonochrome = srcTube.IsAllSameColor();
                LiquidColor topColor = srcTube.GetTopColor();
                int contiguous = srcTube.GetTopContiguousCount();

                for (int dst = 0; dst < tubeCount; dst++)
                {
                    if (src == dst)
                        continue;

                    TubeData dstTube = state.GetTube(dst);
                    if (dstTube.IsEmpty)
                    {
                        if (srcMonochrome || dst != firstEmptyIndex)
                            continue;

                        results.Add(new PuzzleMove(src, dst, Math.Min(contiguous, dstTube.Capacity), topColor));
                    }
                    else if (dstTube.AvailableCapacity > 0 && dstTube.GetTopColor() == topColor)
                    {
                        int amount = Math.Min(contiguous, dstTube.AvailableCapacity);
                        results.Add(new PuzzleMove(src, dst, amount, topColor));
                    }
                }
            }
        }

        private static string GetStateKey(PuzzleState state, bool canonical)
        {
            if (canonical)
                return state.ComputeCanonicalKey();

            // Exact order-dependent key (lossless for any capacity)
            var sb = new System.Text.StringBuilder(state.TubeCount * 20);
            for (int i = 0; i < state.TubeCount; i++)
            {
                if (i > 0) sb.Append('|');
                TubeData t = state.GetTube(i);
                if (t.CanPackIn64Bits())
                    sb.Append(t.PackCanonicalCode().ToString("X"));
                else
                    t.AppendExactSignature(sb);
            }
            return sb.ToString();
        }

        private static int CountInitialLegalMoves(PuzzleState state)
        {
            var moves = new List<PuzzleMove>(16);
            PuzzleRules.GetLegalMoves(state, moves);
            return moves.Count;
        }

        private static PuzzleMove[] ReconstructPath(SearchNode goalNode)
        {
            var list = new List<PuzzleMove>(goalNode.G);
            SearchNode cursor = goalNode;
            while (cursor != null && cursor.Parent != null)
            {
                list.Add(cursor.MoveFromParent);
                cursor = cursor.Parent;
            }
            list.Reverse();
            return list.ToArray();
        }

        private static SolverResult FinalizeResult(SolverStatus status, PuzzleMove[] moves, SolverStatistics stats, long totalBranches, Stopwatch sw)
        {
            sw.Stop();
            stats.Status = status;
            stats.ElapsedMilliseconds = sw.Elapsed.TotalMilliseconds;
            stats.AverageBranchingFactor = stats.StatesExplored > 0 ? (double)totalBranches / stats.StatesExplored : 0.0;
            stats.SolutionLength = moves != null ? moves.Length : 0;
            return new SolverResult(status, moves ?? Array.Empty<PuzzleMove>(), stats);
        }
    }
}
