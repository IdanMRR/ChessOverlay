using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ChessOverlay
{
    #region Data Classes

    public class GameRecord
    {
        public int Id { get; set; }
        public DateTime GameDate { get; set; }
        public string? PlayerName { get; set; }
        public string? PlayerColor { get; set; }
        public string? OpponentName { get; set; }
        public string? GameUrl { get; set; }
        public string? Result { get; set; }
        public string? OpeningName { get; set; }
        public string? OpeningEco { get; set; }
        public int TotalMoves { get; set; }
        public int BrilliantCount { get; set; }
        public int BlunderCount { get; set; }
        public double AverageAccuracy { get; set; }
        public string? FinalFen { get; set; }
    }

    public class MoveRecord
    {
        public int Id { get; set; }
        public int GameId { get; set; }
        public int MoveNumber { get; set; }
        public string Fen { get; set; } = "";
        public string? MovePlayed { get; set; }
        public string? MoveNotation { get; set; }
        public bool IsPlayerMove { get; set; }
        public int EngineScore { get; set; }
        public bool IsMate { get; set; }
        public int MateIn { get; set; }
        public string? BestMove { get; set; }
        public int BestMoveScore { get; set; }
        public string? MoveQuality { get; set; }
        public int WdlWin { get; set; }
        public int WdlDraw { get; set; }
        public int WdlLoss { get; set; }
        public string? TopMovesJson { get; set; }
    }

    public class BrilliantMoveRecord
    {
        public int Id { get; set; }
        public int GameId { get; set; }
        public int MoveId { get; set; }
        public int MoveNumber { get; set; }
        public string? Move { get; set; }
        public string? BrilliantType { get; set; }
        public string? Fen { get; set; }
    }

    public class PlayerStats
    {
        public string? PlayerName { get; set; }
        public int TotalGames { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Draws { get; set; }
        public double WinRate { get; set; }
        public double AverageAccuracy { get; set; }
        public int TotalBrilliantMoves { get; set; }
        public int TotalBlunders { get; set; }
        public string? FavoriteOpening { get; set; }
    }

    #endregion

    public class GameDatabase
    {
        private readonly string _dbPath;
        private readonly Action<string>? _logger;

        public GameDatabase(string? dbPath = null, Action<string>? logger = null)
        {
            _logger = logger;

            if (string.IsNullOrEmpty(dbPath))
            {
                string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string appFolder = Path.Combine(appDataPath, "ChessOverlay");
                Directory.CreateDirectory(appFolder);
                _dbPath = Path.Combine(appFolder, "games.db");
            }
            else
            {
                _dbPath = dbPath;
            }

            Log($"Database path: {_dbPath}");
        }

        private void Log(string message)
        {
            _logger?.Invoke($"[GameDB] {message}");
        }

        public void Initialize()
        {
            Log("Initializing database...");

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Games (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    GameDate DATETIME NOT NULL,
                    PlayerName TEXT,
                    PlayerColor TEXT,
                    OpponentName TEXT,
                    GameUrl TEXT,
                    Result TEXT,
                    OpeningName TEXT,
                    OpeningEco TEXT,
                    TotalMoves INTEGER,
                    BrilliantCount INTEGER,
                    BlunderCount INTEGER,
                    AverageAccuracy REAL,
                    FinalFen TEXT
                );

                CREATE TABLE IF NOT EXISTS Moves (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    GameId INTEGER NOT NULL,
                    MoveNumber INTEGER NOT NULL,
                    Fen TEXT NOT NULL,
                    MovePlayed TEXT,
                    MoveNotation TEXT,
                    IsPlayerMove INTEGER,
                    EngineScore INTEGER,
                    IsMate INTEGER,
                    MateIn INTEGER,
                    BestMove TEXT,
                    BestMoveScore INTEGER,
                    MoveQuality TEXT,
                    WdlWin INTEGER,
                    WdlDraw INTEGER,
                    WdlLoss INTEGER,
                    TopMovesJson TEXT,
                    FOREIGN KEY (GameId) REFERENCES Games(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS BrilliantMoves (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    GameId INTEGER NOT NULL,
                    MoveId INTEGER NOT NULL,
                    MoveNumber INTEGER,
                    Move TEXT,
                    BrilliantType TEXT,
                    Fen TEXT,
                    FOREIGN KEY (GameId) REFERENCES Games(Id) ON DELETE CASCADE,
                    FOREIGN KEY (MoveId) REFERENCES Moves(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS idx_moves_gameid ON Moves(GameId);
                CREATE INDEX IF NOT EXISTS idx_brilliant_gameid ON BrilliantMoves(GameId);
                CREATE INDEX IF NOT EXISTS idx_games_player ON Games(PlayerName);
                CREATE INDEX IF NOT EXISTS idx_games_date ON Games(GameDate);
            ";
            command.ExecuteNonQuery();

            Log("Database initialized successfully");
        }

        #region Game Operations

        public int SaveGame(GameRecord game)
        {
            Log($"Saving game: {game.PlayerName} vs {game.OpponentName}");

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                INSERT INTO Games (GameDate, PlayerName, PlayerColor, OpponentName, GameUrl,
                    Result, OpeningName, OpeningEco, TotalMoves, BrilliantCount, BlunderCount,
                    AverageAccuracy, FinalFen)
                VALUES (@gameDate, @playerName, @playerColor, @opponentName, @gameUrl,
                    @result, @openingName, @openingEco, @totalMoves, @brilliantCount, @blunderCount,
                    @averageAccuracy, @finalFen);
                SELECT last_insert_rowid();
            ";

            command.Parameters.AddWithValue("@gameDate", game.GameDate);
            command.Parameters.AddWithValue("@playerName", game.PlayerName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@playerColor", game.PlayerColor ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@opponentName", game.OpponentName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@gameUrl", game.GameUrl ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@result", game.Result ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@openingName", game.OpeningName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@openingEco", game.OpeningEco ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@totalMoves", game.TotalMoves);
            command.Parameters.AddWithValue("@brilliantCount", game.BrilliantCount);
            command.Parameters.AddWithValue("@blunderCount", game.BlunderCount);
            command.Parameters.AddWithValue("@averageAccuracy", game.AverageAccuracy);
            command.Parameters.AddWithValue("@finalFen", game.FinalFen ?? (object)DBNull.Value);

            var result = command.ExecuteScalar();
            int gameId = Convert.ToInt32(result);
            Log($"Game saved with ID: {gameId}");
            return gameId;
        }

        public List<GameRecord> GetAllGames()
        {
            var games = new List<GameRecord>();

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Games ORDER BY GameDate DESC";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                games.Add(ReadGameFromReader(reader));
            }

            Log($"Retrieved {games.Count} games");
            return games;
        }

        public List<GameRecord> GetGamesByPlayer(string playerName)
        {
            var games = new List<GameRecord>();

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Games WHERE PlayerName = @playerName ORDER BY GameDate DESC";
            command.Parameters.AddWithValue("@playerName", playerName);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                games.Add(ReadGameFromReader(reader));
            }

            return games;
        }

        public GameRecord? GetGameById(int id)
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Games WHERE Id = @id";
            command.Parameters.AddWithValue("@id", id);

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                return ReadGameFromReader(reader);
            }
            return null;
        }

        public void DeleteGame(int id)
        {
            Log($"Deleting game ID: {id}");

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Games WHERE Id = @id";
            command.Parameters.AddWithValue("@id", id);
            command.ExecuteNonQuery();
        }

        private GameRecord ReadGameFromReader(SqliteDataReader reader)
        {
            return new GameRecord
            {
                Id = reader.GetInt32(0),
                GameDate = reader.GetDateTime(1),
                PlayerName = reader.IsDBNull(2) ? null : reader.GetString(2),
                PlayerColor = reader.IsDBNull(3) ? null : reader.GetString(3),
                OpponentName = reader.IsDBNull(4) ? null : reader.GetString(4),
                GameUrl = reader.IsDBNull(5) ? null : reader.GetString(5),
                Result = reader.IsDBNull(6) ? null : reader.GetString(6),
                OpeningName = reader.IsDBNull(7) ? null : reader.GetString(7),
                OpeningEco = reader.IsDBNull(8) ? null : reader.GetString(8),
                TotalMoves = reader.IsDBNull(9) ? 0 : reader.GetInt32(9),
                BrilliantCount = reader.IsDBNull(10) ? 0 : reader.GetInt32(10),
                BlunderCount = reader.IsDBNull(11) ? 0 : reader.GetInt32(11),
                AverageAccuracy = reader.IsDBNull(12) ? 0 : reader.GetDouble(12),
                FinalFen = reader.IsDBNull(13) ? null : reader.GetString(13)
            };
        }

        #endregion

        #region Move Operations

        public void SaveMoves(int gameId, List<MoveRecord> moves)
        {
            Log($"Saving {moves.Count} moves for game {gameId}");

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            using var transaction = connection.BeginTransaction();

            foreach (var move in moves)
            {
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT INTO Moves (GameId, MoveNumber, Fen, MovePlayed, MoveNotation, IsPlayerMove,
                        EngineScore, IsMate, MateIn, BestMove, BestMoveScore, MoveQuality,
                        WdlWin, WdlDraw, WdlLoss, TopMovesJson)
                    VALUES (@gameId, @moveNumber, @fen, @movePlayed, @moveNotation, @isPlayerMove,
                        @engineScore, @isMate, @mateIn, @bestMove, @bestMoveScore, @moveQuality,
                        @wdlWin, @wdlDraw, @wdlLoss, @topMovesJson);
                    SELECT last_insert_rowid();
                ";

                command.Parameters.AddWithValue("@gameId", gameId);
                command.Parameters.AddWithValue("@moveNumber", move.MoveNumber);
                command.Parameters.AddWithValue("@fen", move.Fen);
                command.Parameters.AddWithValue("@movePlayed", move.MovePlayed ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@moveNotation", move.MoveNotation ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@isPlayerMove", move.IsPlayerMove ? 1 : 0);
                command.Parameters.AddWithValue("@engineScore", move.EngineScore);
                command.Parameters.AddWithValue("@isMate", move.IsMate ? 1 : 0);
                command.Parameters.AddWithValue("@mateIn", move.MateIn);
                command.Parameters.AddWithValue("@bestMove", move.BestMove ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@bestMoveScore", move.BestMoveScore);
                command.Parameters.AddWithValue("@moveQuality", move.MoveQuality ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@wdlWin", move.WdlWin);
                command.Parameters.AddWithValue("@wdlDraw", move.WdlDraw);
                command.Parameters.AddWithValue("@wdlLoss", move.WdlLoss);
                command.Parameters.AddWithValue("@topMovesJson", move.TopMovesJson ?? (object)DBNull.Value);

                var result = command.ExecuteScalar();
                move.Id = Convert.ToInt32(result);
            }

            transaction.Commit();
            Log($"Moves saved successfully");
        }

        public List<MoveRecord> GetMovesForGame(int gameId)
        {
            var moves = new List<MoveRecord>();

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Moves WHERE GameId = @gameId ORDER BY MoveNumber";
            command.Parameters.AddWithValue("@gameId", gameId);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                moves.Add(ReadMoveFromReader(reader));
            }

            return moves;
        }

        public MoveRecord? GetMoveAtPosition(int gameId, int moveNumber)
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Moves WHERE GameId = @gameId AND MoveNumber = @moveNumber";
            command.Parameters.AddWithValue("@gameId", gameId);
            command.Parameters.AddWithValue("@moveNumber", moveNumber);

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                return ReadMoveFromReader(reader);
            }
            return null;
        }

        private MoveRecord ReadMoveFromReader(SqliteDataReader reader)
        {
            return new MoveRecord
            {
                Id = reader.GetInt32(0),
                GameId = reader.GetInt32(1),
                MoveNumber = reader.GetInt32(2),
                Fen = reader.GetString(3),
                MovePlayed = reader.IsDBNull(4) ? null : reader.GetString(4),
                MoveNotation = reader.IsDBNull(5) ? null : reader.GetString(5),
                IsPlayerMove = reader.GetInt32(6) == 1,
                EngineScore = reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                IsMate = reader.GetInt32(8) == 1,
                MateIn = reader.IsDBNull(9) ? 0 : reader.GetInt32(9),
                BestMove = reader.IsDBNull(10) ? null : reader.GetString(10),
                BestMoveScore = reader.IsDBNull(11) ? 0 : reader.GetInt32(11),
                MoveQuality = reader.IsDBNull(12) ? null : reader.GetString(12),
                WdlWin = reader.IsDBNull(13) ? 0 : reader.GetInt32(13),
                WdlDraw = reader.IsDBNull(14) ? 0 : reader.GetInt32(14),
                WdlLoss = reader.IsDBNull(15) ? 0 : reader.GetInt32(15),
                TopMovesJson = reader.IsDBNull(16) ? null : reader.GetString(16)
            };
        }

        #endregion

        #region Brilliant Moves

        public int SaveBrilliantMove(int gameId, int moveId, int moveNumber, string move, string brilliantType, string fen)
        {
            Log($"Saving brilliant move: {move} ({brilliantType})");

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                INSERT INTO BrilliantMoves (GameId, MoveId, MoveNumber, Move, BrilliantType, Fen)
                VALUES (@gameId, @moveId, @moveNumber, @move, @brilliantType, @fen);
                SELECT last_insert_rowid();
            ";

            command.Parameters.AddWithValue("@gameId", gameId);
            command.Parameters.AddWithValue("@moveId", moveId);
            command.Parameters.AddWithValue("@moveNumber", moveNumber);
            command.Parameters.AddWithValue("@move", move);
            command.Parameters.AddWithValue("@brilliantType", brilliantType);
            command.Parameters.AddWithValue("@fen", fen);

            var result = command.ExecuteScalar();
            return Convert.ToInt32(result);
        }

        public List<BrilliantMoveRecord> GetBrilliantMovesForGame(int gameId)
        {
            var brilliantMoves = new List<BrilliantMoveRecord>();

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM BrilliantMoves WHERE GameId = @gameId ORDER BY MoveNumber";
            command.Parameters.AddWithValue("@gameId", gameId);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                brilliantMoves.Add(new BrilliantMoveRecord
                {
                    Id = reader.GetInt32(0),
                    GameId = reader.GetInt32(1),
                    MoveId = reader.GetInt32(2),
                    MoveNumber = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                    Move = reader.IsDBNull(4) ? null : reader.GetString(4),
                    BrilliantType = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Fen = reader.IsDBNull(6) ? null : reader.GetString(6)
                });
            }

            return brilliantMoves;
        }

        public List<BrilliantMoveRecord> GetAllBrilliantMoves()
        {
            var brilliantMoves = new List<BrilliantMoveRecord>();

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM BrilliantMoves ORDER BY Id DESC";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                brilliantMoves.Add(new BrilliantMoveRecord
                {
                    Id = reader.GetInt32(0),
                    GameId = reader.GetInt32(1),
                    MoveId = reader.GetInt32(2),
                    MoveNumber = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                    Move = reader.IsDBNull(4) ? null : reader.GetString(4),
                    BrilliantType = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Fen = reader.IsDBNull(6) ? null : reader.GetString(6)
                });
            }

            return brilliantMoves;
        }

        #endregion

        #region Statistics

        public PlayerStats GetPlayerStats(string playerName)
        {
            Log($"Getting stats for player: {playerName}");

            var stats = new PlayerStats { PlayerName = playerName };

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            // Get game counts
            var countCommand = connection.CreateCommand();
            countCommand.CommandText = @"
                SELECT
                    COUNT(*) as TotalGames,
                    SUM(CASE WHEN Result = 'win' THEN 1 ELSE 0 END) as Wins,
                    SUM(CASE WHEN Result = 'loss' THEN 1 ELSE 0 END) as Losses,
                    SUM(CASE WHEN Result = 'draw' THEN 1 ELSE 0 END) as Draws,
                    AVG(AverageAccuracy) as AvgAccuracy,
                    SUM(BrilliantCount) as TotalBrilliants,
                    SUM(BlunderCount) as TotalBlunders
                FROM Games WHERE PlayerName = @playerName
            ";
            countCommand.Parameters.AddWithValue("@playerName", playerName);

            using (var reader = countCommand.ExecuteReader())
            {
                if (reader.Read())
                {
                    stats.TotalGames = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                    stats.Wins = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                    stats.Losses = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
                    stats.Draws = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
                    stats.AverageAccuracy = reader.IsDBNull(4) ? 0 : reader.GetDouble(4);
                    stats.TotalBrilliantMoves = reader.IsDBNull(5) ? 0 : reader.GetInt32(5);
                    stats.TotalBlunders = reader.IsDBNull(6) ? 0 : reader.GetInt32(6);
                }
            }

            if (stats.TotalGames > 0)
            {
                stats.WinRate = (double)stats.Wins / stats.TotalGames * 100;
            }

            // Get favorite opening
            var openingCommand = connection.CreateCommand();
            openingCommand.CommandText = @"
                SELECT OpeningName, COUNT(*) as Count
                FROM Games
                WHERE PlayerName = @playerName AND OpeningName IS NOT NULL
                GROUP BY OpeningName
                ORDER BY Count DESC
                LIMIT 1
            ";
            openingCommand.Parameters.AddWithValue("@playerName", playerName);

            using (var reader = openingCommand.ExecuteReader())
            {
                if (reader.Read() && !reader.IsDBNull(0))
                {
                    stats.FavoriteOpening = reader.GetString(0);
                }
            }

            return stats;
        }

        public int GetTotalGamesCount()
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Games";

            var result = command.ExecuteScalar();
            return Convert.ToInt32(result);
        }

        #endregion
    }
}
