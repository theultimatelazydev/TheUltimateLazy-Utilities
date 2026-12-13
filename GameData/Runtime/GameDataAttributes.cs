using System;

namespace UltimateLazy.Tools.GameData
{
    /// <summary>
    /// Shows data as a table in the Game Data window, one row per entry.
    /// <para>
    /// On a ScriptableObject class, every asset of that class is a row. On a list or array
    /// field of a ScriptableObject, every element of the list is a row. The columns are the
    /// serialized fields of the row.
    /// </para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Field, Inherited = false)]
    public sealed class GameDataTableAttribute : Attribute
    {
        /// <summary>Name on the table's tab.</summary>
        public string Name { get; }

        /// <summary>Tabs are sorted by this, lowest first, then by name.</summary>
        public int Order { get; set; }

        /// <summary>
        /// Name of a field of the row. Rows with the same value in it are shown together under
        /// a heading. Leave empty for a flat list.
        /// </summary>
        public string GroupBy { get; set; }

        /// <summary>
        /// For a list table: name of the text field of the element that names the row. When
        /// empty, a field called "name", "id" or "title" is used if there is one.
        /// </summary>
        public string NameField { get; set; }

        public GameDataTableAttribute(string name)
        {
            Name = name;
        }
    }

    /// <summary>
    /// Shows every asset of a ScriptableObject class as a form on its own tab of the Game Data
    /// window. Meant for settings that exist once, not as rows.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class GameDataFormAttribute : Attribute
    {
        /// <summary>Name on the form's tab.</summary>
        public string Name { get; }

        /// <summary>Tabs are sorted by this, lowest first, then by name.</summary>
        public int Order { get; set; }

        public GameDataFormAttribute(string name)
        {
            Name = name;
        }
    }

    /// <summary>Changes how a field's column looks in the Game Data window. Optional.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class GameDataColumnAttribute : Attribute
    {
        /// <summary>Column heading. When empty, the field's name is used.</summary>
        public string Title { get; set; }

        /// <summary>Column width in pixels. Zero or less picks a width from the field's type.</summary>
        public float Width { get; set; }

        /// <summary>Columns are sorted by this, lowest first. Fields keep their order when equal.</summary>
        public int Order { get; set; }
    }

    /// <summary>Leaves a field out of the Game Data window.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class GameDataHideAttribute : Attribute { }

    /// <summary>
    /// The Game Data window reports an error while this field is empty: an object reference
    /// that points to nothing, or a text with no characters.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class GameDataRequiredAttribute : Attribute { }
}
