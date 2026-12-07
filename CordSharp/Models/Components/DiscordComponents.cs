// =============================================================================
//  DiscordComponents.cs — Polymorphic UI Component Schemas for CordSharp
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Models
// =============================================================================

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Foundational polymorphic abstraction mapping for all message-based interactive UI elements.
    /// Explicitly instructs System.Text.Json to preserve derived metadata configurations across serialization boundaries.
    /// </summary>
    [JsonDerivedType(typeof(DiscordActionRow))]
    [JsonDerivedType(typeof(DiscordButton))]
    [JsonDerivedType(typeof(DiscordSelectMenu))]
    [JsonDerivedType(typeof(DiscordTextDisplay))]
    [JsonDerivedType(typeof(DiscordSection))]
    [JsonDerivedType(typeof(DiscordThumbnail))]
    [JsonDerivedType(typeof(DiscordMediaGallery))]
    [JsonDerivedType(typeof(DiscordFileDisplay))]
    [JsonDerivedType(typeof(DiscordSeparator))]
    [JsonDerivedType(typeof(DiscordContainer))]
    [JsonDerivedType(typeof(DiscordLabel))]
    [JsonDerivedType(typeof(DiscordFileUpload))]
    [JsonDerivedType(typeof(DiscordRadioGroup))]
    [JsonDerivedType(typeof(DiscordCheckboxGroup))]
    [JsonDerivedType(typeof(DiscordCheckbox))]
    [JsonDerivedType(typeof(DiscordTextInput))]
    public abstract class DiscordComponent
    {
        [JsonPropertyName("id")]
        public int? Id { get; set; }

        [JsonPropertyName("type")]
        public int Type { get; set; }
    }

    /// <summary>
    /// Type 1 Component serving as a layout grid block capable of hosting buttons or menus.
    /// </summary>
    public class DiscordActionRow : DiscordComponent
    {
        [JsonPropertyName("components")]
        public List<DiscordComponent> Components { get; set; } = new();

        public DiscordActionRow()
        {
            Type = 1;
        }

        public DiscordActionRow AddButton(DiscordButton button)
        {
            if (button != null)
            {
                Components.Add(button);
            }
            return this;
        }

        public DiscordActionRow AddSelectMenu(DiscordSelectMenu menu)
        {
            if (menu != null)
            {
                Components.Add(menu);
            }
            return this;
        }
    }

    /// <summary>
    /// Type 2 Component creating clickable interactive push buttons.
    /// Styles: 1 (Primary), 2 (Secondary), 3 (Success), 4 (Danger), 5 (Link)
    /// </summary>
    public class DiscordButton : DiscordComponent
    {
        [JsonPropertyName("style")]
        public int Style { get; set; }

        [JsonPropertyName("label")]
        public string? Label { get; set; }

        [JsonPropertyName("custom_id")]
        public string? CustomId { get; set; }

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("disabled")]
        public bool Disabled { get; set; }

        public DiscordButton()
        {
            Type = 2;
        }
    }

    /// <summary>
    /// Type 3 Component implementing multi-option choice dropdown selectors.
    /// </summary>
    public class DiscordSelectMenu : DiscordComponent
    {
        [JsonPropertyName("custom_id")]
        public string CustomId { get; set; } = string.Empty;

        [JsonPropertyName("options")]
        public List<object> Options { get; set; } = new();

        [JsonPropertyName("placeholder")]
        public string? Placeholder { get; set; }

        [JsonPropertyName("min_values")]
        public int MinValues { get; set; } = 1;

        [JsonPropertyName("max_values")]
        public int MaxValues { get; set; } = 1;

        public DiscordSelectMenu()
        {
            Type = 3;
        }
    }
}
