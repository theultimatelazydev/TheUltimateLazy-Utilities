using System.Collections.Generic;
using System.Linq;
using UltimateLazy.Tools.GameData;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Runs the Game Data window's checks from code, for example to stop a build while the
    /// data has errors.
    /// </summary>
    public static class GameDataValidation
    {
        /// <summary>A problem found in the project's game data.</summary>
        public readonly struct Problem
        {
            /// <summary>Name of the table or form, as on its tab.</summary>
            public readonly string Table;

            /// <summary>Name of the row, or null when the problem is about the whole table.</summary>
            public readonly string Entry;
            public readonly GameDataIssue Issue;

            /// <summary>The asset the problem is in.</summary>
            public readonly UnityEngine.Object Asset;

            public Problem(
                string table,
                string entry,
                GameDataIssue issue,
                UnityEngine.Object asset
            )
            {
                Table = table;
                Entry = entry;
                Issue = issue;
                Asset = asset;
            }

            public bool IsError => Issue.Severity == GameDataIssueSeverity.Error;

            public override string ToString()
            {
                var where = string.IsNullOrEmpty(Entry) ? Table : $"{Table} > {Entry}";
                return $"{Issue.Severity}: {where}: {Issue.Message}";
            }
        }

        /// <summary>Checks every table and form in the project and returns what is wrong.</summary>
        public static List<Problem> ValidateAll()
        {
            var problems = new List<Problem>();

            foreach (var schema in GameDataSchema.FindAll())
            {
                using (var table = new GameDataTable(schema))
                {
                    table.Refresh();

                    foreach (var row in table.Rows)
                    {
                        problems.AddRange(
                            row.Issues.Select(issue => new Problem(
                                schema.Name,
                                row.Name,
                                issue,
                                row.Asset
                            ))
                        );
                    }

                    problems.AddRange(
                        table.TableIssues.Select(issue => new Problem(
                            schema.Name,
                            null,
                            issue,
                            table.Assets.FirstOrDefault()
                        ))
                    );
                }
            }

            return problems;
        }

        /// <summary>True when any table or form has an error (warnings don't count).</summary>
        public static bool HasErrors()
        {
            return ValidateAll().Any(problem => problem.IsError);
        }
    }
}
