# Rms.Risk.Mango.Pivot.UI

## Overview

This package provides a collection of Blazor UI components designed for Pivot functionality and general form support. It aims to deliver a rich user interface experience for data pivoting and interactive forms, primarily for use within the Rms.Risk.Mango ecosystem.

As indicated by its package tags (`pivot forge ui blazor razor shared form components`), this library is focused on:
- Pivot table and data visualization UI.
- UI elements for "Forge" platform.
- General Blazor and Razor shared components.
- Components to facilitate form building.

## Features

*   **Pivot UI Components**: Specialized Blazor components for creating and interacting with pivot tables and related data visualizations.
*   **Form Support Components**: A comprehensive set of reusable Blazor components to build forms, including inputs, validation helpers, and more.
*   **Shared UI Elements**: Common UI elements and utilities to ensure a consistent look and feel.
*   **Static Assets**: Includes necessary static assets (CSS/JS) in its `wwwroot` folder, accessible via `_content/Rms.Risk.Mango.Pivot.UI/`.
*   **Visual aggregation editor**: Reusable MongoDB stage, expression and bounded document-preview controls in `AggregationEditor`, using the Night palette.

## Visual aggregation editor

`AggregationEditor.AggregationEditor` takes an `AggregationEditorState` through
`Value`/`ValueChanged` and optional captured `AggregationEditorContext` callbacks
for previews and field discovery. It does not depend on app session services.
Use `ReadOnly`/`ReadOnlyReason` to disable authoring and `Active` to suspend
execution while retaining a hidden editor's undo history.

The host owns authorization, preprocessing, persistence and database access.
Callbacks must honor cancellation and enforce server-side result/time bounds;
the application's `AggregationEditorHost` is the MongoDB/Pivot implementation.
Persist the unresolved document metadata, not preview results, and update
`Context.Identity` whenever the captured execution context changes.

The host must load its generated `{AssemblyName}.styles.css` stylesheet. The UI
library uses `StaticWebAssetProjectMode=Default` so this bundle automatically
imports the library's scoped styles, including the editor's three-column layout.
The highlighted stage editor reuses the host's CodeMirror initialization helpers.
Its lifecycle is owned by the UI library's `formCodeEditor.js` module, including
cleanup and guarding delayed callbacks after stage selection changes; hosts do
not need a global `DashboardUtils.CodeEditor_Dispose` function.

The editor defaults to AFH presentation. The AFH/JSON selection controls stage
cards, the selected stage's `FormCodeEditor` and generated pipeline source together.
Only the selected card is editable, using a double-height source area and a
palette-derived orange border. The three columns scroll independently; the right
column contains stage syntax help followed by incoming field suggestions.
The grouped library covers every `stage_def` family, including search/ranking,
diagnostics, document sources and output stages. AFH and muted MongoDB operator
names appear together in the library and cards; search accepts either name or a
category. Existing execution guards still reject write/stream previews.
Changed stage source is validated and applied after a 600 ms typing pause, without
an Apply button. Invalid drafts keep the last valid stage and display the blocking
error; unexpanded parameters alone are not errors. Pending stage edits are also validated before selection changes, dialog acceptance
and host editor switches or execution.
`AggregationEditorDialog` accepts the selected syntax, not the opening syntax;
Pivot applies the matching query type. Its visual and full-text views share the
same editing-area height; the text view uses `FormCodeEditor` with AFH/JSON highlighting.
The standalone `/user/aggregate` page always
shows the visual editor and retains JSON storage; clipboard export and formatting
follow the selected mode, and paste accepts either syntax. The separate `/user/afh`
page is removed. Its viewport-height layout and help links now belong to Aggregation.

`AggregationTemplate` provides shared, grammar-recognized `[NAME]` parameters,
preserving each occurrence's expression/member position through conversion and
execution. It does not generate comment parameters or move predicates. Legacy
AFH comments remain executable but require an explicit rewrite before conversion.
JSON and complete source editing remain available. Stage options and
expressions are edited directly in the selected stage; nested pipelines have independent
stage containers. See the [user guide](../Rms.Risk.Mango/wwwroot/docs/visual-aggregation-editor.md)
for limits, placeholders and mode-switch behavior.

## Installation

To use Rms.Risk.Mango.Pivot.UI in your Blazor project, install the NuGet package.

Using the .NET CLI:
```bash
dotnet add package Rms.Risk.Mango.Pivot.UI
```

Or via the NuGet Package Manager Console in Visual Studio:
```
Install-Package Rms.Risk.Mango.Pivot.UI
```

## Usage

After installing the package, you will typically need to:

1.  **Import Namespaces**:
    Add the relevant `@using` statements to your `_Imports.razor` file or directly in your `.razor` components where the UI elements are used. For example:
    ```razor
    @using Rms.Risk.Mango.Pivot.UI.Components // Example, actual namespaces may vary
    @using Rms.Risk.Mango.Pivot.UI.Forms     // Example, actual namespaces may vary
    ```

2.  **Register Services (if applicable)**:
    If the library exposes services that need to be registered (e.g., for Blazored.Modal), add them to your `Program.cs` (for .NET 6+ Blazor apps) or `Startup.cs` (for older versions).
    ```csharp
    // In Program.cs
    // builder.Services.AddBlazoredModal(); // Example for a dependency
    // Potentially other services from this library
    ```

3.  **Include CSS/JS**:
    If the library has global CSS or JS files necessary for its components, you might need to link them in your main layout file (`_Layout.cshtml` or `MainLayout.razor`) or `index.html`. Static assets from this RCL are served from `_content/Rms.Risk.Mango.Pivot.UI/`.
    For example:
    ```html
    <link href="_content/Rms.Risk.Mango.Pivot.UI/styles.css" rel="stylesheet" />
    ```
    (Note: The specific file names like `styles.css` are illustrative.)

## Dependencies

This package utilizes the following external NuGet packages:

*   **BlazorDateRangePicker**: For date range selection UI.
*   **Blazored.Modal**: For modal dialog functionality.
*   **ChartJs.Blazor.Fork**: For rendering charts using Chart.js.

## Bundled Libraries

The following project dependencies are included directly within this NuGet package (due to `PrivateAssets="All"` setting) and do not need to be installed separately by the consuming project:

*   `Rms.Risk.Mango.Language.csproj`
*   `Rms.Risk.Mango.Pivot.Core.csproj`
*   `Rms.Risk.Mango.Interfaces.csproj`

This packaging strategy ensures that the specific versions of these core and language libraries used during the development of `Rms.Risk.Mango.Pivot.UI` are the ones used at runtime, simplifying dependency management for consumers.

## Building the Package

This project is configured to automatically generate a NuGet package (`.nupkg`) and a symbols package (`.snupkg`) upon building the project in Release configuration.

Key MSBuild properties for packaging:
```xml
<GeneratePackageOnBuild>true</GeneratePackageOnBuild>
<IncludeSymbols>true</IncludeSymbols>
<SymbolPackageFormat>snupkg</SymbolPackageFormat>
<DebugType>portable</DebugType>
```

The `IncludeProjectReferencesWithPrivateAssetsAttributeInPackage` target bundles project dependencies marked with `PrivateAssets="All"`. The package contains their implementation assemblies and XML documentation under `lib/net11.0`; those assemblies are used for both compilation and runtime.

## Contributing

Please refer to the contribution guidelines of the Rms.Risk.Mango project if you wish to contribute.

