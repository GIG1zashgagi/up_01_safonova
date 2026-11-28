using System;
using System.Data;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WpfApp1
{
    public partial class MainWindow : Window
    {
        private DataTable tablePotentials;
        private DataTable tableNorthWest;
        private DataTable tableMinElement;

        public MainWindow()
        {
            InitializeComponent();
            InitTable(ref tablePotentials, GridPotentials);
            InitTable(ref tableNorthWest, GridNorthWest);
            InitTable(ref tableMinElement, GridMinElement);
        }

        private void InitTable(ref DataTable dt, DataGrid grid)
        {
            dt = new DataTable();
            dt.Columns.Add("Поставщик", typeof(string));
            for (int j = 1; j <= 5; j++)
                dt.Columns.Add($"B{j}", typeof(double));
            dt.Columns.Add("Запас", typeof(double));

            dt.Rows.Add("A1", 40, 19, 25, 25, 35, 230);
            dt.Rows.Add("A2", 49, 26, 27, 18, 38, 250);
            dt.Rows.Add("A3", 46, 27, 36, 40, 45, 170);
            dt.Rows.Add("Потребности", 140, 90, 160, 110, 150, 0);

            grid.ItemsSource = dt.DefaultView;
        }

        private DataTable GetActiveTable()
        {
            if (MainTabControl.SelectedIndex == 0) return tablePotentials;
            if (MainTabControl.SelectedIndex == 1) return tableNorthWest;
            if (MainTabControl.SelectedIndex == 2) return tableMinElement;
            return null;
        }

        private DataGrid GetActiveGrid()
        {
            if (MainTabControl.SelectedIndex == 0) return GridPotentials;
            if (MainTabControl.SelectedIndex == 1) return GridNorthWest;
            if (MainTabControl.SelectedIndex == 2) return GridMinElement;
            return null;
        }

        private void RefreshGrid(DataTable dt, DataGrid grid)
        {
            grid.ItemsSource = null;
            grid.ItemsSource = dt.DefaultView;
            grid.UpdateLayout();
        }

        private void ClearTable_Click(object sender, RoutedEventArgs e)
        {
            var dt = GetActiveTable();
            if (dt == null) return;

            foreach (DataRow row in dt.Rows)
            {
                for (int j = 1; j < dt.Columns.Count; j++)
                {
                    row[j] = 0.0;
                }
            }

            RefreshGrid(dt, GetActiveGrid());
        }

        private void AddRow_Click(object sender, RoutedEventArgs e)
        {
            var dt = GetActiveTable();
            if (dt == null) return;

            int newRowIndex = dt.Rows.Count - 1;
            if (newRowIndex < 0) return;

            var newRow = dt.NewRow();
            newRow[0] = $"A{newRowIndex + 1}";

            for (int j = 1; j < dt.Columns.Count - 1; j++)
                newRow[j] = 10.0;
            newRow[dt.Columns.Count - 1] = 100.0;

            dt.Rows.InsertAt(newRow, newRowIndex);
            RefreshGrid(dt, GetActiveGrid());
        }

        private void AddCol_Click(object sender, RoutedEventArgs e)
        {
            var dt = GetActiveTable();
            if (dt == null) return;

            int maxB = 0;
            foreach (DataColumn col in dt.Columns)
            {
                if (col.ColumnName.StartsWith("B") && int.TryParse(col.ColumnName.Substring(1), out int num))
                {
                    if (num > maxB) maxB = num;
                }
            }

            string newColName = $"B{maxB + 1}";
            int newColIndex = dt.Columns.Count - 1;

            DataColumn newCol = new DataColumn(newColName, typeof(double));
            dt.Columns.Add(newCol);
            newCol.SetOrdinal(newColIndex);

            foreach (DataRow row in dt.Rows)
            {
                if (row[0].ToString() == "Потребности")
                    row[newColIndex] = 100.0;
                else
                    row[newColIndex] = 10.0;
            }

            RefreshGrid(dt, GetActiveGrid());
        }

        private void RemoveRow_Click(object sender, RoutedEventArgs e)
        {
            var dt = GetActiveTable();
            if (dt == null || dt.Rows.Count <= 2) return;

            dt.Rows.RemoveAt(dt.Rows.Count - 2);
            for (int i = 0; i < dt.Rows.Count - 1; i++)
                dt.Rows[i][0] = $"A{i + 1}";

            RefreshGrid(dt, GetActiveGrid());
        }

        private void RemoveCol_Click(object sender, RoutedEventArgs e)
        {
            var dt = GetActiveTable();
            if (dt == null || dt.Columns.Count <= 3) return;

            dt.Columns.RemoveAt(dt.Columns.Count - 2);
            RefreshGrid(dt, GetActiveGrid());
        }

        private void SolvePotentials_Click(object sender, RoutedEventArgs e)
        {
            Solve(tablePotentials, SolveMethod.Potentials, InitialGridPotentials, OptimalGridPotentials, LogPotentials);
        }

        private void SolveNorthWest_Click(object sender, RoutedEventArgs e)
        {
            Solve(tableNorthWest, SolveMethod.NorthWest, null, ResultGridNorthWest, LogNorthWest);
        }

        private void SolveMinElement_Click(object sender, RoutedEventArgs e)
        {
            Solve(tableMinElement, SolveMethod.MinElement, null, ResultGridMinElement, LogMinElement);
        }

        private void Solve(DataTable dt, SolveMethod method, DataGrid initialGrid, DataGrid optimalGrid, TextBox logBox)
        {
            try
            {
                if (dt.Rows.Count < 2) return;

                int rows = dt.Rows.Count - 1;
                int cols = dt.Columns.Count - 2;

                double[,] cost = new double[rows, cols];
                double[] supply = new double[rows];
                double[] demand = new double[cols];

                for (int i = 0; i < rows; i++)
                {
                    supply[i] = Convert.ToDouble(dt.Rows[i]["Запас"]);
                    for (int j = 0; j < cols; j++)
                        cost[i, j] = Convert.ToDouble(dt.Rows[i][j + 1]);
                }

                var demandRow = dt.Rows[rows];
                for (int j = 0; j < cols; j++)
                    demand[j] = Convert.ToDouble(demandRow[j + 1]);

                var solver = new TransportSolver(cost, supply, demand);
                solver.Solve(method);

                if (initialGrid != null)
                    initialGrid.ItemsSource = ToDataTable(solver.InitialPlan, solver.M, solver.N).DefaultView;

                optimalGrid.ItemsSource = ToDataTable(solver.OptimalPlan, solver.M, solver.N).DefaultView;

                logBox.Text = solver.Log + $"\nМинимальная стоимость перевозок: {solver.OptimalCost:F2}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private DataTable ToDataTable(double[,] matrix, int rows, int cols)
        {
            var dt = new DataTable();
            dt.Columns.Add("", typeof(string));
            for (int j = 0; j < cols; j++)
                dt.Columns.Add($"B{j + 1}", typeof(double));

            for (int i = 0; i < rows; i++)
            {
                var row = dt.NewRow();
                row[0] = $"A{i + 1}";
                for (int j = 0; j < cols; j++)
                    row[j + 1] = matrix[i, j];
                dt.Rows.Add(row);
            }
            return dt;
        }

        private void ExportToExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Filter = "CSV файл (*.csv)|*.csv|Все файлы (*.*)|*.*",
                    FileName = "Транспортная_задача.csv"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    string path = saveFileDialog.FileName;
                    var sb = new StringBuilder();

                    sb.AppendLine(" ИСХОДНЫЕ ДАННЫЕ ");
                    var inputDt = GetActiveTable();
                    WriteDataTableToCsv(sb, inputDt);
                    sb.AppendLine();

                    if (MainTabControl.SelectedIndex == 0)
                    {
                        sb.AppendLine(" НАЧАЛЬНЫЙ ПЛАН ");
                        WriteDataTableToCsv(sb, GetTableFromGrid(InitialGridPotentials));
                        sb.AppendLine();

                        sb.AppendLine(" ОПТИМАЛЬНЫЙ ПЛАН ");
                        WriteDataTableToCsv(sb, GetTableFromGrid(OptimalGridPotentials));
                        sb.AppendLine();

                        sb.AppendLine(" ЖУРНАЛ РЕШЕНИЯ ");
                        sb.AppendLine(LogPotentials.Text.Replace("\n", "\r\n"));
                    }
                    else if (MainTabControl.SelectedIndex == 1)
                    {
                        sb.AppendLine(" РЕЗУЛЬТАТ (СЗУ) ");
                        WriteDataTableToCsv(sb, GetTableFromGrid(ResultGridNorthWest));
                        sb.AppendLine();

                        sb.AppendLine(" ЖУРНАЛ РЕШЕНИЯ ");
                        sb.AppendLine(LogNorthWest.Text.Replace("\n", "\r\n"));
                    }
                    else if (MainTabControl.SelectedIndex == 2)
                    {
                        sb.AppendLine(" РЕЗУЛЬТАТ (МИН. ЭЛЕМЕНТ) ");
                        WriteDataTableToCsv(sb, GetTableFromGrid(ResultGridMinElement));
                        sb.AppendLine();

                        sb.AppendLine(" ЖУРНАЛ РЕШЕНИЯ ");
                        sb.AppendLine(LogMinElement.Text.Replace("\n", "\r\n"));
                    }

                    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                    MessageBox.Show("Данные успешно экспортированы!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при экспорте: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private DataTable GetTableFromGrid(DataGrid grid)
        {
            if (grid.ItemsSource is DataView dv)
                return dv.Table;
            return null;
        }

        private void WriteDataTableToCsv(StringBuilder sb, DataTable dt)
        {
            if (dt == null) return;

            for (int i = 0; i < dt.Columns.Count; i++)
            {
                sb.Append(dt.Columns[i].ColumnName);
                if (i < dt.Columns.Count - 1) sb.Append(";");
            }
            sb.AppendLine();

            foreach (DataRow row in dt.Rows)
            {
                for (int i = 0; i < dt.Columns.Count; i++)
                {
                    var val = row[i]?.ToString() ?? "";
                    if (val.Contains(";") || val.Contains("\""))
                        val = "\"" + val.Replace("\"", "\"\"") + "\"";

                    sb.Append(val);
                    if (i < dt.Columns.Count - 1) sb.Append(";");
                }
                sb.AppendLine();
            }
        }
    }
}