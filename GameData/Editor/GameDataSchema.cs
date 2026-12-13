using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UltimateLazy.Tools.GameData;
using UnityEditor;
using UnityEngine;
using Logger = UnityEngine.Debug;

namespace UltimateLazy.Tools.Editor
{
    internal enum GameDataTableKind
    {
        /// <summary>One row per asset of a ScriptableObject class.</summary>
        Assets,

        /// <summary>One row per element of a list inside a ScriptableObject.</summary>
        List,

        /// <summary>Every asset of a ScriptableObject class shown as a form.</summary>
        Form,
    }

    /// <summary>A field of a row that fits in one cell.</summary>
    internal sealed class GameDataColumn
    {
        public string Field;
        public string Title;
        public float Width;
        public int Order;
        public bool IsRequired;
        public bool HasMin;
        public float Min;
        public bool HasRange;
        public float RangeMin;
        public float RangeMax;
    }

    /// <summary>What a tab of the Game Data window shows, read from the attributes in the code.</summary>
    internal sealed class GameDataSchema
    {
        public string Name;
        public int Order;
        public GameDataTableKind Kind;

        /// <summary>The ScriptableObject class the data lives in.</summary>
        public Type AssetType;

        /// <summary>For a list table, the list field of <see cref="AssetType"/>.</summary>
        public FieldInfo ListField;

        /// <summary>Type of a row: the asset class, or the list's element class.</summary>
        public Type RowType;
        public string GroupBy;
        public string NameField;

        /// <summary>Fields shown as columns.</summary>
        public readonly List<GameDataColumn> Columns = new List<GameDataColumn>();

        /// <summary>Fields too big for a cell (lists, nested objects), edited below the table.</summary>
        public readonly List<string> DetailFields = new List<string>();

        private static readonly string[] DefaultNameFields =
        {
            "name",
            "id",
            "title",
            "_name",
            "_id",
            "_title",
        };

        /// <summary>Every table and form declared in the project's code, in tab order.</summary>
        public static List<GameDataSchema> FindAll()
        {
            var schemas = new List<GameDataSchema>();

            foreach (var type in TypeCache.GetTypesWithAttribute<GameDataTableAttribute>())
            {
                if (!IsUsableAssetType(type, "GameDataTable"))
                {
                    continue;
                }

                var attribute = type.GetCustomAttribute<GameDataTableAttribute>();
                var schema = new GameDataSchema
                {
                    Name = attribute.Name,
                    Order = attribute.Order,
                    Kind = GameDataTableKind.Assets,
                    AssetType = type,
                    RowType = type,
                    GroupBy = attribute.GroupBy,
                };
                schema.ReadFields();
                schemas.Add(schema);
            }

            foreach (var field in TypeCache.GetFieldsWithAttribute<GameDataTableAttribute>())
            {
                var elementType = GetElementType(field.FieldType);
                if (elementType == null)
                {
                    Logger.LogWarning(
                        $"[GameData] {field.DeclaringType?.Name}.{field.Name} has [GameDataTable] but is "
                            + "not a list or an array, so it is not shown."
                    );
                    continue;
                }

                if (!IsUsableAssetType(field.DeclaringType, "GameDataTable"))
                {
                    continue;
                }

                var attribute = field.GetCustomAttribute<GameDataTableAttribute>();
                var schema = new GameDataSchema
                {
                    Name = attribute.Name,
                    Order = attribute.Order,
                    Kind = GameDataTableKind.List,
                    AssetType = field.DeclaringType,
                    ListField = field,
                    RowType = elementType,
                    GroupBy = attribute.GroupBy,
                    NameField = attribute.NameField,
                };
                schema.ReadFields();
                schema.PickNameField();
                schemas.Add(schema);
            }

            foreach (var type in TypeCache.GetTypesWithAttribute<GameDataFormAttribute>())
            {
                if (!IsUsableAssetType(type, "GameDataForm"))
                {
                    continue;
                }

                var attribute = type.GetCustomAttribute<GameDataFormAttribute>();
                var schema = new GameDataSchema
                {
                    Name = attribute.Name,
                    Order = attribute.Order,
                    Kind = GameDataTableKind.Form,
                    AssetType = type,
                    RowType = type,
                };
                schema.ReadFields();
                schemas.Add(schema);
            }

            return schemas
                .OrderBy(schema => schema.Order)
                .ThenBy(schema => schema.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool IsUsableAssetType(Type type, string attributeName)
        {
            if (type != null && typeof(ScriptableObject).IsAssignableFrom(type))
            {
                return true;
            }

            Logger.LogWarning(
                $"[GameData] {type?.Name} uses [{attributeName}] but is not a ScriptableObject, so it "
                    + "is not shown."
            );
            return false;
        }

        private static Type GetElementType(Type type)
        {
            if (type.IsArray)
            {
                return type.GetElementType();
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return type.GetGenericArguments()[0];
            }

            return null;
        }

        private void ReadFields()
        {
            var index = 0;

            foreach (var field in GetSerializedFields(RowType))
            {
                index++;

                if (
                    field.IsDefined(typeof(GameDataHideAttribute), true)
                    || field.IsDefined(typeof(HideInInspector), true)
                    || field.IsDefined(typeof(GameDataTableAttribute), true)
                )
                {
                    continue;
                }

                if (!TryGetDefaultWidth(field.FieldType, out var width))
                {
                    DetailFields.Add(field.Name);
                    continue;
                }

                var settings = field.GetCustomAttribute<GameDataColumnAttribute>(true);
                var min = field.GetCustomAttribute<MinAttribute>(true);
                var range = field.GetCustomAttribute<RangeAttribute>(true);

                Columns.Add(
                    new GameDataColumn
                    {
                        Field = field.Name,
                        Title = !string.IsNullOrEmpty(settings?.Title)
                            ? settings.Title
                            : ObjectNames.NicifyVariableName(field.Name),
                        Width = settings != null && settings.Width > 0f ? settings.Width : width,
                        // Fields keep their declaration order unless an explicit order says otherwise.
                        Order = (settings?.Order ?? 0) * 10000 + index,
                        IsRequired = field.IsDefined(typeof(GameDataRequiredAttribute), true),
                        HasMin = min != null,
                        Min = min?.min ?? 0f,
                        HasRange = range != null,
                        RangeMin = range?.min ?? 0f,
                        RangeMax = range?.max ?? 0f,
                    }
                );
            }

            Columns.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        private void PickNameField()
        {
            var texts = GetSerializedFields(RowType)
                .Where(field => field.FieldType == typeof(string))
                .Select(field => field.Name)
                .ToList();

            if (!string.IsNullOrEmpty(NameField) && !texts.Contains(NameField))
            {
                Logger.LogWarning(
                    $"[GameData] Table \"{Name}\": NameField \"{NameField}\" is not a text field of "
                        + $"{RowType.Name}."
                );
                NameField = null;
            }

            if (string.IsNullOrEmpty(NameField))
            {
                NameField = DefaultNameFields.FirstOrDefault(texts.Contains);
            }

            // The name has its own column, so it is not repeated among the others.
            if (!string.IsNullOrEmpty(NameField))
            {
                Columns.RemoveAll(column => column.Field == NameField);
            }
        }

        /// <summary>The fields Unity saves for a type, base classes first.</summary>
        private static IEnumerable<FieldInfo> GetSerializedFields(Type type)
        {
            var chain = new List<Type>();
            for (
                var current = type;
                current != null
                    && current != typeof(object)
                    && current != typeof(ScriptableObject)
                    && current != typeof(UnityEngine.Object);
                current = current.BaseType
            )
            {
                chain.Insert(0, current);
            }

            const BindingFlags flags =
                BindingFlags.Instance
                | BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.DeclaredOnly;

            foreach (var current in chain)
            {
                foreach (var field in current.GetFields(flags))
                {
                    if (field.IsInitOnly || field.IsLiteral || field.IsNotSerialized)
                    {
                        continue;
                    }

                    if (!field.IsPublic && !field.IsDefined(typeof(SerializeField), true))
                    {
                        continue;
                    }

                    yield return field;
                }
            }
        }

        /// <summary>True for types that fit in one cell, with a sensible width for them.</summary>
        private static bool TryGetDefaultWidth(Type type, out float width)
        {
            if (type == typeof(bool))
            {
                width = 46f;
            }
            else if (type.IsEnum || type == typeof(LayerMask))
            {
                width = 110f;
            }
            else if (type.IsPrimitive)
            {
                width = 70f;
            }
            else if (type == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                width = 150f;
            }
            else if (type == typeof(Vector2) || type == typeof(Vector2Int))
            {
                width = 130f;
            }
            else if (type == typeof(Vector3) || type == typeof(Vector3Int))
            {
                width = 190f;
            }
            else if (type == typeof(Color) || type == typeof(Color32))
            {
                width = 70f;
            }
            else if (type == typeof(AnimationCurve) || type == typeof(Gradient))
            {
                width = 90f;
            }
            else
            {
                width = 0f;
                return false;
            }

            return true;
        }
    }
}
