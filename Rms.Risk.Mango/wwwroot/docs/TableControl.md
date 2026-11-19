# TableControl Component Documentation  

The `TableControl` component is a highly customizable Blazor table control designed for displaying, filtering, sorting, and paginating tabular data.  

## Features  
- **Dynamic Columns**: Define columns dynamically with support for templates.  
- **Filtering**: Apply column-based filters with exact or partial matches.  
- **Sorting**: Sort data by columns, including absolute sorting.  
- **Pagination**: Navigate through data with configurable page sizes.  
- **Totals Row**: Display a totals row for numeric columns.  
- **Clipboard Support**: Copy all table data to the clipboard.  

---

## Parameters  

| Parameter                  | Type                                      | Description                                                                                     | Default Value |  
|----------------------------|-------------------------------------------|-------------------------------------------------------------------------------------------------|---------------|  
| `Items`                    | `IPivotedData`                           | Original tabular source; row callbacks use its source-row indices.                              | Empty pivot   |
| `Grouping`                 | `ITableGroupingAdapter?`                 | Optional caller-owned grouping configuration, adapter, commands and notifications.              | `null`        |
| `PageSize`                 | `int`                                    | Detail rows per flat page, or top-level groups per grouped page.                                 | `10`          |
| `PagerSize`                | `int`                                    | Number of pages to display in the pagination control.                                           | `5`           |  
| `Class`                    | `string?`                                | CSS class for the table container.                                                             | `null`        |  
| `TableClass`               | `string?`                                | CSS class for the table element.                                                               | `null`        |  
| `Filterable`               | `bool`                                   | Enables or disables the filter row.                                                            | `false`       |  
| `Selectable`               | `bool`                                   | Enables row selection.                                                                          | `false`       |  
| `SelectedRow`              | `int?`                                   | The currently selected source-row index.                                                        | `null`        |
| `SelectedColumn`           | `string?`                                | The currently selected column.                                                                 | `null`        |  
| `SelectionChanged`         | `EventCallback<(int row, string col)>`    | Callback triggered when a detail cell is selected.                                              | `null`        |
| `RowClass`                 | `Func<IPivotedData, int, string>`         | Function to apply custom CSS classes to original detail rows.                                  | `""`          |
| `AbsoluteSort`             | `bool`                                   | Enables absolute sorting for numeric columns.                                                  | `true`        |  
| `Totals`                   | `IMinMaxCache?`                          | Provides totals for numeric columns.                                                           | `null`        |  
| `CellClass`                | `Func<IPivotedData, int, TableColumnControl, string>` | Custom CSS classes for detail cells.                                                 | Default logic |
| `CellStyle`                | `Func<IPivotedData, int, TableColumnControl, string>` | Custom inline styles for detail cells.                                               | `""`          |

---

## Usage Examples  

### Basic Table  

```razor
<TableControl Items="@data">
    <TableColumnControl Name="Desk" Field="Desk" />
    <TableColumnControl Name="Amount" Field="Amount" Format="N0" />
</TableControl>
```

## Optional grouping

`Grouping` is the **only** additional TableControl parameter. Leave it null for the existing behavior.
Keep one adapter instance per table; the caller owns its lifetime. No source cells are copied, reordered,
or replaced. Ordinary templates, styling callbacks, selection, and drilldown keep receiving the original
`IPivotedData` and source-row index. Synthetic group headers never enter those callbacks.

```razor
<TableControl Items="@data" Grouping="@grouping" PageSize="10">
    <TableColumnControl Name="Region" Field="Region" ShowTotals="false" />
    <TableColumnControl Name="Desk" Field="Desk" ShowTotals="false" />
    <TableColumnControl Name="Amount" Field="Amount" Format="N0" />
</TableControl>

@code {
    private readonly ArrayBasedPivotData data = new(["Region", "Desk", "Amount"]);
    private readonly PivotDefinition definition = new()
    {
        KeyFields = ["Region", "Desk"],
        DataFields = ["Amount"]
    };
    private PivotTableGroupingAdapter grouping = null!;

    protected override async Task OnInitializedAsync()
    {
        grouping = new(data, definition);
        grouping.SettingsChanged = settings => SaveGroupingSettingsAsync(settings);
        grouping.ExpansionChanged = change => OnExpansionChangedAsync(change);
        await grouping.SetSettingsAsync(new()
        {
            Fields = ["Region", "Desk"],
            InitialExpanded = false,
            HideRepeatedKeys = true
        });
    }

    private Task SaveGroupingSettingsAsync(TableGroupingSettings settings) => Task.CompletedTask;
    private Task OnExpansionChangedAsync(TableGroupExpansion change) => Task.CompletedTask;
}
```

The Grouping editor reuses the Pivot key selector: select/unselect fields and drag selected fields to reorder.
It updates the same object retained by the caller. `Settings.Fields` contains original field identities;
headers use returned labels. Empty fields restore the flat view. Set `ShowEditor = false` to configure grouping
exclusively through the caller.

Call `SetSettingsAsync(...)` to change options, `ExpandAllAsync()` / `CollapseAllAsync()` for all filtered
groups across all pages, and `InvalidateAsync()` after in-place data edits. Initial expansion applies when
establishing a hierarchy, not every render. Expansion notifications are awaited; `Group == null` denotes
a bulk change. Individual integer group handles belong to the current view revision, not permanent storage.
Settings and expansion callbacks are configured on the adapter, not on TableControl. UI callers should
invoke these operations on their renderer context.

### Behavior and scale

- Grouped rows use Blazor `Virtualize`. Hosts that serve their own copy of `blazor.web.js` must keep
  it in sync with the ASP.NET Core runtime; a stale copy fails with
  "The call to 'OnSpacerBeforeVisible' expects '4' parameters, but received '3'".
- Grouping is presentation-only; it never changes query `KeyFields` or reruns a query.
  TableControl itself does not persist settings. Pivot components can persist field selection through
  `PivotDefinition.EnableGrouping` and `GroupingFields`; see [Pivot options](PivotOptionsComponent.md).
- Filters retain existing formatted/exact matching behavior and apply to detail rows before grouping and sums.
  Empty groups disappear. Collapsing does not remove matching rows or alter totals/charts.
- Sibling groups default to typed key order. Sorting a grouped-key column sorts siblings at that level;
  other columns sort detail rows within each leaf. Equal detail values retain source order.
- Key equality uses raw typed comparisons, not formatted labels. Numeric values of different runtime types
  remain different keys. Unsupported non-comparable key types fail explicitly.
- Summaries follow existing `IMinMaxCache`/totals arithmetic and `TableColumnControl.ShowTotals`.
  The default adapter sums returned numeric data fields, never key fields. As with current totals,
  double/int/long/uint/ulong are supported and totals accumulate in double; decimal/float are not added.
  Averages/ratios are sums of displayed values, not weighted recomputations.
- Default field mapping uses `PivotDefinition` and `ArrayBasedPivotData.HeadersMap` for renamed columns.
  Missing selected fields or ambiguous returned mappings are explicit errors. Custom/2D/transformed results
  needing other mappings or aggregation can supply their own `ITableGroupingAdapter`.
- For custom queries, returned non-data columns are also selectable, including fields projected under
  `_id` that are not in the query's `KeyFields`. `Ccy` and `_id.Ccy` both resolve to the flattened `Ccy`
  column, including after column renaming/reordering. Data columns are excluded from these extra choices.
- Custom-query output columns without column descriptors use a sample of at most 200 rows to enable
  totals for double/integer values. Nulls are ignored; all-null, mixed non-numeric, string, decimal and
  float samples do not infer totals. Group summaries also include these numeric output columns even
  when absent from `DataFields`, excluding query and selected grouping keys. Explicit descriptor
  settings remain authoritative for display. Inferred columns use the existing totals arithmetic.
- Trailing grouping levels are omitted while every group at that level contains exactly one matching
  source row. Pruning repeats toward the first field; if all levels disappear the table uses its flat
  renderer and row pager. One non-singleton group preserves a level for the whole result, not just its page.
  Filtering recalculates pruning without changing the saved/editor field list. Repeated-key suppression
  applies only to retained levels; group cells show values without repeating the column name.
  Group rows use normal font weight and a 12% translucent white inset layer over every cell's
  background, including the expand/collapse cell. The layer is applied inline so it does not
  depend on the host loading isolated component styles.
  Group column styling receives a representative original source row; ordinary totals styling is unchanged.
  Clicking anywhere on a group row, including its summaries, toggles expansion. The caret button
  also supports keyboard activation and toggles only once. Group summaries have no separate click
  callback; ordinary detail-row selection callbacks are unchanged.
- Sorting a summarized column also orders sibling groups at every level by their filtered sum, in the
  selected direction. Absolute sorting compares the absolute value of the signed sum, not the sum of
  absolute values. Ties retain their original group order; groups without a sum retain their positions.
  Columns with no summary do not reorder groups. Details continue to sort within their leaf groups.
  Group sorting scans only the selected summary column for each level and stores temporary numeric
  totals, without copying cells or populating every group's full summary cache.
- `PageSize` counts top-level groups. A scrollable viewport virtualizes their expanded descendants.
  The viewport is always sized to show the page's top-level group count of rows (measured from
  rendered row heights), so a collapsed page shows all its roots without scrolling and an expanded
  page keeps the same number of visible rows, scrolling only the extra expanded rows.
  Expanded subgroups belong to their parent and do not consume additional root-page slots.
  The pager reports the current page's top-level group count separately from the total.
  Internal overlapping coordinate segments keep browser spacer heights bounded; scrolling moves between
  segments automatically, and **Go to visible row** seeks directly within the current root page.
  Row navigation is under **Grouping**, beside **Expand all** / **Collapse all**. In grouped mode,
  the column/filter header and totals/footer remain fixed while details scroll between them; the pager
  stays outside the scrolling viewport. Grouped tables use separate borders with zero spacing to
  prevent scrolling content bleeding above the sticky header. These layout changes do not apply
  to ordinary flat tables.
  Virtual windows carry their own row positions, so an overlapping refresh cannot invalidate rows
  still being rendered from the previous window. This metadata does not copy source cell values.
  Viewport and virtual-spacer geometry changes reload the visible window automatically, so the
  initial collapsed view fills the viewport without requiring an extra **Collapse all** click.
  New root pages reset the virtual window and scroll position. Empty views require no row seek;
  pending seeks are cancelled when their view changes. Positioning failures are logged and shown
  by the row-navigation controls without terminating the interactive table.
  No detail data is truncated. Ancestor context remains available when headers scroll offscreen.
- Grouped virtualization requires consistent detail-row heights. Mixed-height/wrapping templates can
  cause scroll jumps, especially across coordinate segments; they are not currently supported reliably.
  The ordinary ungrouped renderer has no new row-height restriction.
- `HideRepeatedKeys` suppresses grouped-key text in detail cells only; raw data, filters, exports, and callbacks
  are unchanged. Transpose is unavailable while grouped; its existing availability returns when grouping clears.
- Existing clipboard/CSV actions remain flat. The table copies matching detail rows, including collapsed ones;
  Pivot copy/export retains its existing source/filter behavior. Group headers and subtotals are not exported.
- Memory scales with source-row integer indices and compact group descriptors, not rows times columns.
  Sorting uses a second integer buffer; existing flat-order callback lists may need another buffer.
  High-cardinality metadata can approach rows times grouping levels. Summaries are demand-calculated and
  cached for at most 64 groups; calculating a large group still requires scanning its rows.
- Replacing data/changing count rebuilds the view; same-instance, same-count edits require `InvalidateAsync()`.
  Do not mutate source values while an index build is running. The table detaches its subscriptions on
  adapter replacement/disposal without disposing caller-owned state.

Pivot components accept and forward the same optional grouping object. `PivotTableComponent` and
`ReadOnlyPivotTable` bind it to their displayed data and executed definition; `PivotComponent` and
`SimplePivotComponent` forward it. `ReadOnlyPivotComponent` has no definition and therefore requires an
adapter already configured with field metadata.
