using System.Collections.Generic;

namespace UltimateLazy.Tools.GameData
{
    /// <summary>How serious a problem in the data is.</summary>
    public enum GameDataIssueSeverity
    {
        /// <summary>Probably a mistake, but the game still works.</summary>
        Warning,

        /// <summary>The data is wrong and the game would break or misbehave.</summary>
        Error,
    }

    /// <summary>One problem found in the data.</summary>
    public readonly struct GameDataIssue
    {
        public readonly GameDataIssueSeverity Severity;

        /// <summary>What is wrong, written for whoever edits the data.</summary>
        public readonly string Message;

        /// <summary>Name of the field the problem is in, or null when it is about the whole entry.</summary>
        public readonly string Field;

        public GameDataIssue(GameDataIssueSeverity severity, string message, string field)
        {
            Severity = severity;
            Message = message;
            Field = field;
        }
    }

    /// <summary>Collects the problems a <see cref="IGameDataValidated"/> entry finds in itself.</summary>
    public sealed class GameDataIssues
    {
        private readonly List<GameDataIssue> _issues = new List<GameDataIssue>();

        /// <summary>Everything reported so far.</summary>
        public IReadOnlyList<GameDataIssue> All => _issues;

        /// <summary>Reports data that is wrong. Name the field so its cell gets highlighted.</summary>
        public void Error(string message, string field = null)
        {
            _issues.Add(new GameDataIssue(GameDataIssueSeverity.Error, message, field));
        }

        /// <summary>Reports data that looks like a mistake. Name the field so its cell gets highlighted.</summary>
        public void Warning(string message, string field = null)
        {
            _issues.Add(new GameDataIssue(GameDataIssueSeverity.Warning, message, field));
        }
    }

    /// <summary>
    /// Implement on a ScriptableObject or on a list element shown in the Game Data window to
    /// add your own checks to the built-in ones.
    /// </summary>
    public interface IGameDataValidated
    {
        /// <summary>Report what is wrong with this entry, if anything.</summary>
        void Validate(GameDataIssues issues);
    }
}
