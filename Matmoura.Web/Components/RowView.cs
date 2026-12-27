namespace Matmoura.Web.Components;

/// <summary>How one line of <see cref="Rows{TRow}"/> looks and what screen readers say for it.</summary>
public sealed record RowView(string Id, string Name, string Sub, string Price, bool Done, string TickLabel, string OpenLabel, bool Late = false);

/// <summary>One part of a ring chart. <paramref name="Color"/> is the name of a colour in app.css.</summary>
public sealed record Part(string Name, string Color, decimal Value);
