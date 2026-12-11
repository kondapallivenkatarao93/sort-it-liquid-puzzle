using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Data
{
    [Serializable]
    public sealed class SerializedTubeData
    {
        public int tubeId;
        public int capacity = 4;
        public LiquidColor[] units = Array.Empty<LiquidColor>();
    }

    [Serializable]
    public sealed class SerializedMoveData
    {
        public int sourceIndex;
        public int destinationIndex;
        public int amount;
        public LiquidColor color;
    }

    [Serializable]
    public sealed class LevelDataDto
    {
        public int schemaVersion = 1;
        public int levelNumber = 1;
        public int numberOfColors = 2;
        public int tubeCapacity = 4;
        public int emptyTubes = 2;
        public DifficultyTier difficulty = DifficultyTier.Easy;
        public int targetMoves = 4;
        public int optimalMoves = 4;
        public int seed = 0;
        public float difficultyScore = 1f;
        public SerializedTubeData[] tubes = Array.Empty<SerializedTubeData>();
        public SerializedMoveData[] solution = Array.Empty<SerializedMoveData>();
    }

    /// <summary>
    /// Authored or generated level asset supporting ScriptableObject persistence and JSON import/export.
    /// </summary>
    [CreateAssetMenu(fileName = "Level_001", menuName = "Sort It/Level Data")]
    public sealed class LevelData : ScriptableObject
    {
        [SerializeField] private int levelNumber = 1;
        [SerializeField] private int numberOfColors = 2;
        [SerializeField] private int tubeCapacity = 4;
        [SerializeField] private int numberOfEmptyTubes = 2;
        [SerializeField] private DifficultyTier difficulty = DifficultyTier.Tutorial;
        [SerializeField] private int targetMoves = 4;
        [SerializeField] private int optimalMoves = 4;
        [SerializeField] private int generationSeed = 0;
        [SerializeField] private float difficultyScore = 1f;
        [SerializeField] private SerializedTubeData[] startingTubes = Array.Empty<SerializedTubeData>();
        [SerializeField] private SerializedMoveData[] optionalSolution = Array.Empty<SerializedMoveData>();

        public int LevelNumber => levelNumber;
        public int NumberOfColors => numberOfColors;
        public int TubeCapacity => tubeCapacity;
        public int NumberOfEmptyTubes => numberOfEmptyTubes;
        public DifficultyTier Difficulty => difficulty;
        public int TargetMoves => targetMoves;
        public int OptimalMoves => optimalMoves;
        public int GenerationSeed => generationSeed;
        public float DifficultyScore => difficultyScore;
        public IReadOnlyList<SerializedTubeData> StartingTubes => startingTubes;
        public IReadOnlyList<SerializedMoveData> OptionalSolution => optionalSolution;

        public void Initialize(
            int levelNumber,
            int numberOfColors,
            int tubeCapacity,
            int numberOfEmptyTubes,
            DifficultyTier difficulty,
            int targetMoves,
            int optimalMoves,
            int generationSeed,
            float difficultyScore,
            PuzzleState startingState,
            IReadOnlyList<PuzzleMove> solution = null)
        {
            this.levelNumber = levelNumber;
            this.numberOfColors = numberOfColors;
            this.tubeCapacity = tubeCapacity;
            this.numberOfEmptyTubes = numberOfEmptyTubes;
            this.difficulty = difficulty;
            this.targetMoves = targetMoves;
            this.optimalMoves = optimalMoves;
            this.generationSeed = generationSeed;
            this.difficultyScore = difficultyScore;

            if (startingState != null)
            {
                startingTubes = new SerializedTubeData[startingState.TubeCount];
                for (int i = 0; i < startingState.TubeCount; i++)
                {
                    TubeData t = startingState.GetTube(i);
                    var arr = new LiquidColor[t.FillCount];
                    for (int u = 0; u < t.FillCount; u++)
                        arr[u] = t.GetUnitAt(u);

                    startingTubes[i] = new SerializedTubeData
                    {
                        tubeId = t.TubeId,
                        capacity = t.Capacity,
                        units = arr
                    };
                }
            }
            else
            {
                startingTubes = Array.Empty<SerializedTubeData>();
            }

            if (solution != null && solution.Count > 0)
            {
                optionalSolution = new SerializedMoveData[solution.Count];
                for (int i = 0; i < solution.Count; i++)
                {
                    optionalSolution[i] = new SerializedMoveData
                    {
                        sourceIndex = solution[i].SourceIndex,
                        destinationIndex = solution[i].DestinationIndex,
                        amount = solution[i].Amount,
                        color = solution[i].Color
                    };
                }
            }
            else
            {
                optionalSolution = Array.Empty<SerializedMoveData>();
            }
        }

        public PuzzleState CreateStartingState()
        {
            if (!Validate(out string error))
                throw new InvalidOperationException($"Level {levelNumber} failed validation: {error}");

            return CreateStateFromDto(ToDto());
        }

        public bool Validate(out string error)
        {
            return ValidateDto(ToDto(), out error);
        }

        public LevelDataDto ToDto()
        {
            var dto = new LevelDataDto
            {
                schemaVersion = 1,
                levelNumber = levelNumber,
                numberOfColors = numberOfColors,
                tubeCapacity = tubeCapacity,
                emptyTubes = numberOfEmptyTubes,
                difficulty = difficulty,
                targetMoves = targetMoves,
                optimalMoves = optimalMoves,
                seed = generationSeed,
                difficultyScore = difficultyScore,
                tubes = startingTubes != null ? new SerializedTubeData[startingTubes.Length] : Array.Empty<SerializedTubeData>(),
                solution = optionalSolution != null ? new SerializedMoveData[optionalSolution.Length] : Array.Empty<SerializedMoveData>()
            };

            for (int i = 0; i < dto.tubes.Length; i++)
            {
                var src = startingTubes[i];
                var unitCopy = src.units != null ? (LiquidColor[])src.units.Clone() : Array.Empty<LiquidColor>();
                dto.tubes[i] = new SerializedTubeData
                {
                    tubeId = src.tubeId,
                    capacity = src.capacity,
                    units = unitCopy
                };
            }

            for (int i = 0; i < dto.solution.Length; i++)
            {
                var m = optionalSolution[i];
                dto.solution[i] = new SerializedMoveData
                {
                    sourceIndex = m.sourceIndex,
                    destinationIndex = m.destinationIndex,
                    amount = m.amount,
                    color = m.color
                };
            }

            return dto;
        }

        public void ApplyDto(LevelDataDto dto)
        {
            if (dto == null)
                throw new ArgumentNullException(nameof(dto));
            if (!ValidateDto(dto, out string error))
                throw new InvalidOperationException($"Invalid LevelDataDto: {error}");

            levelNumber = dto.levelNumber;
            numberOfColors = dto.numberOfColors;
            tubeCapacity = dto.tubeCapacity;
            numberOfEmptyTubes = dto.emptyTubes;
            difficulty = dto.difficulty;
            targetMoves = dto.targetMoves;
            optimalMoves = dto.optimalMoves;
            generationSeed = dto.seed;
            difficultyScore = dto.difficultyScore;

            startingTubes = new SerializedTubeData[dto.tubes.Length];
            for (int i = 0; i < dto.tubes.Length; i++)
            {
                var src = dto.tubes[i];
                startingTubes[i] = new SerializedTubeData
                {
                    tubeId = src.tubeId,
                    capacity = src.capacity,
                    units = src.units != null ? (LiquidColor[])src.units.Clone() : Array.Empty<LiquidColor>()
                };
            }

            if (dto.solution != null)
            {
                optionalSolution = new SerializedMoveData[dto.solution.Length];
                for (int i = 0; i < dto.solution.Length; i++)
                {
                    var m = dto.solution[i];
                    optionalSolution[i] = new SerializedMoveData
                    {
                        sourceIndex = m.sourceIndex,
                        destinationIndex = m.destinationIndex,
                        amount = m.amount,
                        color = m.color
                    };
                }
            }
            else
            {
                optionalSolution = Array.Empty<SerializedMoveData>();
            }
        }

        public string ToJson(bool prettyPrint = true)
        {
            return JsonUtility.ToJson(ToDto(), prettyPrint);
        }

        public static LevelDataDto FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Level JSON cannot be null or empty.", nameof(json));

            LevelDataDto dto = JsonUtility.FromJson<LevelDataDto>(json);
            if (!ValidateDto(dto, out string error))
                throw new InvalidOperationException($"Invalid level JSON: {error}");
            return dto;
        }

        public static bool TryFromJson(string json, out LevelDataDto dto, out string error)
        {
            dto = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Level JSON is empty.";
                return false;
            }

            try
            {
                dto = JsonUtility.FromJson<LevelDataDto>(json);
            }
            catch (Exception ex)
            {
                error = $"JSON parse failure: {ex.Message}";
                return false;
            }

            if (!ValidateDto(dto, out error))
            {
                dto = null;
                return false;
            }
            return true;
        }

        public static PuzzleState CreateStateFromDto(LevelDataDto dto)
        {
            if (!ValidateDto(dto, out string error))
                throw new InvalidOperationException($"Invalid LevelDataDto: {error}");

            var tubes = new TubeData[dto.tubes.Length];
            for (int i = 0; i < dto.tubes.Length; i++)
            {
                var t = dto.tubes[i];
                tubes[i] = new TubeData(t.tubeId, t.capacity, t.units);
            }
            return new PuzzleState(tubes, 0);
        }

        public static bool ValidateDto(LevelDataDto dto, out string error)
        {
            if (dto == null)
            {
                error = "Level DTO is null.";
                return false;
            }
            if (dto.levelNumber <= 0)
            {
                error = $"Level number must be positive (got {dto.levelNumber}).";
                return false;
            }
            if (dto.tubeCapacity <= 0)
            {
                error = $"Tube capacity must be positive (got {dto.tubeCapacity}).";
                return false;
            }
            if (dto.numberOfColors < 1 || dto.numberOfColors > 8)
            {
                error = $"Number of colors must be between 1 and 8 (got {dto.numberOfColors}).";
                return false;
            }
            if (dto.emptyTubes < 0)
            {
                error = $"Empty tube count cannot be negative (got {dto.emptyTubes}).";
                return false;
            }
            if (dto.tubes == null || dto.tubes.Length == 0)
            {
                error = "Level has no tubes.";
                return false;
            }

            int expectedTotalTubes = dto.numberOfColors + dto.emptyTubes;
            if (dto.tubes.Length != expectedTotalTubes)
            {
                error = $"Expected {expectedTotalTubes} tubes ({dto.numberOfColors} colors + {dto.emptyTubes} empty), found {dto.tubes.Length}.";
                return false;
            }

            var colorCounts = new Dictionary<LiquidColor, int>();
            int actualEmpty = 0;
            bool allTubesMonochromeOrEmpty = true;

            for (int i = 0; i < dto.tubes.Length; i++)
            {
                SerializedTubeData t = dto.tubes[i];
                if (t == null)
                {
                    error = $"Tube at index {i} is null.";
                    return false;
                }
                if (t.capacity != dto.tubeCapacity)
                {
                    error = $"Tube {i} capacity ({t.capacity}) does not match level tubeCapacity ({dto.tubeCapacity}).";
                    return false;
                }
                int count = t.units != null ? t.units.Length : 0;
                if (count > t.capacity)
                {
                    error = $"Tube {i} is overfilled ({count}/{t.capacity}).";
                    return false;
                }
                if (count == 0)
                {
                    actualEmpty++;
                    continue;
                }

                LiquidColor first = t.units[0];
                bool tubeSameColor = count == t.capacity;

                for (int u = 0; u < count; u++)
                {
                    LiquidColor c = t.units[u];
                    if (c == LiquidColor.None || !Enum.IsDefined(typeof(LiquidColor), c))
                    {
                        error = $"Tube {i} contains invalid liquid color '{c}' at slot {u}.";
                        return false;
                    }
                    if (c != first)
                        tubeSameColor = false;

                    colorCounts.TryGetValue(c, out int prev);
                    colorCounts[c] = prev + 1;
                }

                if (!tubeSameColor)
                    allTubesMonochromeOrEmpty = false;
            }

            if (colorCounts.Count != dto.numberOfColors)
            {
                error = $"Expected {dto.numberOfColors} distinct colors, found {colorCounts.Count}.";
                return false;
            }

            foreach (var kv in colorCounts)
            {
                if (kv.Value != dto.tubeCapacity)
                {
                    error = $"Color {kv.Key} has {kv.Value} units, expected {dto.tubeCapacity}.";
                    return false;
                }
            }

            if (actualEmpty < dto.emptyTubes)
            {
                error = $"Expected at least {dto.emptyTubes} empty tubes, found {actualEmpty}.";
                return false;
            }

            if (allTubesMonochromeOrEmpty)
            {
                error = "Level is already in a solved state.";
                return false;
            }

            error = null;
            return true;
        }
    }
}
