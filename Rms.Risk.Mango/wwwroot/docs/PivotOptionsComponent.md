# PivotOptionsComponent

The `PivotOptionsComponent` is a Blazor component designed to provide a user interface for configuring pivot table options. It allows users to customize various aspects of a pivot table, such as column order, renaming, highlighting, and visualization settings.

## Features

- **User Visibility Toggle**: Allows toggling the visibility of the pivot for users.
- **Column Customization**: Supports reordering and renaming columns.
- **Highlighting**: Enables highlighting the top/bottom N% of data.
- **Totals Row**: Provides an option to show or hide the totals row.
- **Table Grouping**: Enables hierarchical grouping with an ordered list of key fields.
- **2D Pivot Configuration**: Allows creating and configuring 2D pivots with row headers, column headers, and data fields.
- **Line Chart Configuration**: Enables creating line charts with options for labels, data, legends, and visual styles.

## Parameters

| Parameter  | Type                | Default Value | Description                                                                 |
|------------|---------------------|---------------|-----------------------------------------------------------------------------|
| `Class`    | `string`            | `""`          | CSS class to apply to the root container of the component.                 |
| `Pivot`    | `PivotDefinition?`  | `null`        | The pivot definition object to configure.                                  |

## Properties

| Property                  | Type                | Description                                                                 |
|---------------------------|---------------------|-----------------------------------------------------------------------------|
| `RenameColumns`           | `string`           | A newline-separated string for renaming columns in the format `key=value`. |
| `ColumnOrder`             | `string`           | A newline-separated string for specifying the order of columns.            |
| `Pivot2DRows`             | `string`           | A newline-separated string for specifying row headers in a 2D pivot.       |
| `Pivot2DCol`              | `string`           | The column header for a 2D pivot.                                          |
| `Pivot2DData`             | `string`           | The data field for a 2D pivot.                                             |
| `Pivot2DDataTypeColumn`   | `string`           | The data type column for a 2D pivot.                                       |
| `LineChartXAxis`          | `string`           | The X-axis labels for a line chart.                                        |
| `LineChartYAxis`          | `string`           | A newline-separated string for the Y-axis data of a line chart.            |
| `LineChartAdditionalKeys` | `string`           | A newline-separated string for additional dataset keys in a line chart.    |
| `LineChartShowLegend`     | `bool`             | Indicates whether to show the legend in a line chart.                      |
| `LineChartSteppedLine`    | `bool`             | Indicates whether the line chart uses stepped lines.                       |
| `LineChartFill`           | `bool`             | Indicates whether the line chart area is filled.                           |

## Behavior

- **Dynamic State Updates**: The component dynamically updates its state when the `Pivot` parameter changes.
- **Table Grouping Options**: `Pivot.EnableGrouping` defaults to false. When enabled,
  `Pivot.GroupingFields` contains original key field names, one per line in hierarchy order.
  An empty list selects string-typed returned key columns in `KeyFields` order, ignoring non-string keys.
  Explicit lists may include non-string keys. These settings persist with the Pivot and do not change
  aggregation queries or copy source cells.
  For custom queries, explicit fields may also name returned keys projected under `_id`, even when absent
  from the query's `KeyFields` (`Ccy` and `_id.Ccy` are accepted). Such returned non-data fields also appear
  in the interactive editor. Singleton-only trailing levels are automatically hidden without removing
  their saved selections.
- **Interactive Grouping Editor**: Selecting, removing or reordering fields in the displayed table updates
  the same saved grouping list (including the editable definition used by Save/Save As). Loading the Pivot
  restores that order in the editor. Clearing all editor fields also disables `EnableGrouping`, so reloading
  does not unexpectedly reinstate automatic string-key grouping. Save, Save As and Share capture the
  currently resolved key list, even if it came from automatic string-key selection without an editor edit.
- **2D Pivot Options**: Additional options for 2D pivots are displayed only when the `Make2DPivot` property is enabled.
- **Line Chart Options**: Additional options for line charts are displayed only when the `MakeLineChart` property is enabled.
- **Validation**: Ensures valid input for properties like column renaming and ordering.

## Usage

### Example: Basic Usage
