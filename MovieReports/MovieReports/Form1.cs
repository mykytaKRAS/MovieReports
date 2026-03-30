using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Npgsql;
using Word = Microsoft.Office.Interop.Word;
using Excel = Microsoft.Office.Interop.Excel;

namespace MovieReports
{
    public partial class MainForm : Form
    {
        private string connStr =
            "Host=localhost;Port=5432;Username=postgres;Password=proatITEVERg;Database=MovieReportDB";

        public MainForm()
        {
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            LoadGenres();
            LoadMovies();
        }

        private void LoadMovies()
        {
            using (var conn = new NpgsqlConnection(connStr))
            {
                conn.Open();

                string sql = @"
                    SELECT m.title, m.release_year, m.rating,
                           d.full_name AS director,
                           g.name AS genre
                    FROM movies m
                    JOIN directors d ON m.director_id = d.id
                    JOIN genres g ON m.genre_id = g.id
                ";

                var da = new NpgsqlDataAdapter(sql, conn);
                var dt = new DataTable();
                da.Fill(dt);

                dgvMovies.DataSource = dt;
            }
        }

        private void LoadGenres()
        {
            using (var conn = new NpgsqlConnection(connStr))
            {
                conn.Open();

                string sql = "SELECT name FROM genres";

                var cmd = new NpgsqlCommand(sql, conn);
                var reader = cmd.ExecuteReader();

                cbGenre.Items.Clear();
                cbGenre.Items.Add("All");

                while (reader.Read())
                {
                    cbGenre.Items.Add(reader.GetString(0));
                }

                cbGenre.SelectedIndex = 0;
            }
        }
        private void ApplyFilters()
        {
            if (!(dgvMovies.DataSource is DataTable dt)) return;

            List<string> filters = new List<string>();


            if (!string.IsNullOrWhiteSpace(txtSearch.Text))
                filters.Add($"title LIKE '%{txtSearch.Text}%'");


            if (!string.IsNullOrWhiteSpace(txtDirector.Text))
                filters.Add($"director LIKE '%{txtDirector.Text}%'");


            if (!string.IsNullOrWhiteSpace(txtYear.Text) && int.TryParse(txtYear.Text, out _))
                filters.Add($"release_year = {txtYear.Text}");


            if (!string.IsNullOrWhiteSpace(txtValueBiggerThan.Text) && double.TryParse(txtValueBiggerThan.Text, out _))
                filters.Add($"rating > {txtValueBiggerThan.Text.Replace(",", ".")}");


            if (!string.IsNullOrWhiteSpace(txtValueLesserThan.Text) && double.TryParse(txtValueLesserThan.Text, out _))
                filters.Add($"rating < {txtValueLesserThan.Text.Replace(",", ".")}");

            if (cbGenre.SelectedItem != null && cbGenre.SelectedItem.ToString() != "All")
                filters.Add($"genre = '{cbGenre.SelectedItem.ToString()}'");

            dt.DefaultView.RowFilter = string.Join(" AND ", filters);
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }

        private void cbGenre_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cbGenre.SelectedItem.ToString() == "All")
            {
                LoadMovies();
                return;
            }

            using (var conn = new NpgsqlConnection(connStr))
            {
                conn.Open();

                string sql = @"
            SELECT m.title, m.release_year, m.rating,
                   d.full_name AS director,
                   g.name AS genre
            FROM movies m
            JOIN directors d ON m.director_id = d.id
            JOIN genres g ON m.genre_id = g.id
            WHERE g.name = @genre
        ";

                var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("genre", cbGenre.SelectedItem.ToString());

                var da = new NpgsqlDataAdapter(cmd);
                var dt = new DataTable();
                da.Fill(dt);

                dgvMovies.DataSource = dt;
            }
            ApplyFilters();
        }

        private void txtDirector_TextChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }

        private void txtYear_TextChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }

        private void txtValueBiggerThan_TextChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }

        private void txtValueLesserThan_TextChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }
        private void btnWord_Click(object sender, EventArgs e)
        {
            try
            {
                if (dgvMovies.Rows.Count == 0)
                {
                    MessageBox.Show("Немає даних для експорту!");
                    return;
                }

                var movies = new List<(string Title, string Director, string Genre, int Year, double Rating)>();

                foreach (DataGridViewRow r in dgvMovies.Rows)
                {
                    if (r.IsNewRow) continue;
                    string title = r.Cells["title"].Value?.ToString() ?? "";
                    string director = r.Cells["director"].Value?.ToString() ?? "";
                    string genre = r.Cells["genre"].Value?.ToString() ?? "";
                    int year = Convert.ToInt32(r.Cells["release_year"].Value);
                    double rating = Convert.ToDouble(r.Cells["rating"].Value);
                    movies.Add((title, director, genre, year, rating));
                }

                double avgRating = Math.Round(movies.Average(m => m.Rating), 2);
                double maxRating = movies.Max(m => m.Rating);
                double minRating = movies.Min(m => m.Rating);
                int totalMovies = movies.Count;

                var byGenre = movies.GroupBy(m => m.Genre).OrderByDescending(g => g.Count()).ToList();
                var byDirector = movies.GroupBy(m => m.Director).OrderByDescending(g => g.Count()).ToList();
                var top3 = movies.OrderByDescending(m => m.Rating).Take(3).ToList();

                // =========================
                // ІМ'Я ФАЙЛУ
                // =========================
                string dateStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
                string genreLabel = cbGenre.SelectedItem?.ToString() == "All" ? "AllGenres" : cbGenre.SelectedItem?.ToString();
                string searchLabel = string.IsNullOrWhiteSpace(txtSearch.Text) ? "" : "_Search-" + txtSearch.Text.Trim();
                string fileName = $"Report_{genreLabel}{searchLabel}_{dateStamp}.docx";
                string savePath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    fileName
                );

                Word.Application app = new Word.Application();
                Word.Document doc = app.Documents.Add();
                app.Visible = true;

                // ---------- ЗАГОЛОВОК ----------
                Word.Paragraph titlePar = doc.Paragraphs.Add();
                titlePar.Range.Text = "Movie Database — Analytical Report";
                titlePar.Range.Font.Size = 14;
                titlePar.Range.Font.Bold = 1;
                titlePar.Range.ParagraphFormat.Alignment = Word.WdParagraphAlignment.wdAlignParagraphCenter;
                titlePar.Range.InsertParagraphAfter();

                AppendText(doc, "Generated: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"), false);
                AppendText(doc, "\n\n", false);

                // ---------- ЗАГАЛЬНА СТАТИСТИКА ----------
                AppendText(doc, "GENERAL STATISTICS\n", true);
                AppendText(doc, "Total movies in selection: ", false);
                AppendText(doc, totalMovies.ToString(), true);
                AppendText(doc, "\nAverage rating: ", false);
                AppendText(doc, avgRating.ToString(), true);
                AppendText(doc, "\nHighest rating: ", false);
                AppendText(doc, maxRating.ToString(), true);
                AppendText(doc, "\nLowest rating: ", false);
                AppendText(doc, minRating.ToString(), true);
                AppendText(doc, "\n\n", false);

                // ---------- TOP-3 ----------
                AppendText(doc, "TOP-3 MOVIES BY RATING\n", true);
                for (int i = 0; i < top3.Count; i++)
                {
                    var m = top3[i];
                    AppendText(doc, $"{i + 1}. ", false);
                    AppendText(doc, m.Title, true);
                    AppendText(doc, $"  ({m.Year})  |  Director: ", false);
                    AppendText(doc, m.Director, true);
                    AppendText(doc, "  |  Rating: ", false);
                    AppendText(doc, m.Rating.ToString(), true);
                    AppendText(doc, "\n", false);
                }
                AppendText(doc, "\n", false);

                // ---------- РОЗБИВКА ПО ЖАНРАХ ----------
                AppendText(doc, "BREAKDOWN BY GENRE\n", true);
                foreach (var g in byGenre)
                {
                    double genreAvg = Math.Round(g.Average(m => m.Rating), 2);
                    AppendText(doc, g.Key, true);
                    AppendText(doc, $" — {g.Count()} movie(s),  avg. rating: ", false);
                    AppendText(doc, genreAvg.ToString(), true);
                    AppendText(doc, "\n", false);
                }
                AppendText(doc, "\n", false);

                // ---------- РОЗБИВКА ПО РЕЖИСЕРАХ ----------
                AppendText(doc, "BREAKDOWN BY DIRECTOR\n", true);
                foreach (var d in byDirector)
                {
                    double dirAvg = Math.Round(d.Average(m => m.Rating), 2);
                    AppendText(doc, d.Key, true);
                    AppendText(doc, $" — {d.Count()} movie(s),  avg. rating: ", false);
                    AppendText(doc, dirAvg.ToString(), true);
                    AppendText(doc, "\n", false);
                }

                // =========================
                // ЗБЕРІГАЄМО
                // =========================
                doc.SaveAs2(savePath);
                MessageBox.Show($"Звіт збережено:\n{savePath}", "Збережено", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Word error: " + ex.Message);
            }
        }

        // =========================
        // ДОПОМІЖНА ФУНКЦІЯ
        // =========================
        private void AppendText(Word.Document doc, string text, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;

            Word.Range range = doc.Range(doc.Content.End - 1, doc.Content.End - 1);
            range.Text = text;
            range.Font.Bold = bold ? 1 : 0;
        }

        private void btnExcel_Click(object sender, EventArgs e)
        {
            try
            {
                // =========================
                // ІМ'Я ФАЙЛУ
                // =========================
                string dateStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
                string genreLabel = cbGenre.SelectedItem?.ToString() == "All" ? "AllGenres" : cbGenre.SelectedItem?.ToString();
                string searchLabel = string.IsNullOrWhiteSpace(txtSearch.Text) ? "" : "_Search-" + txtSearch.Text.Trim();
                string fileName = $"Movies_{genreLabel}{searchLabel}_{dateStamp}.xlsx";
                string savePath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    fileName
                );

                Excel.Application app = new Excel.Application();
                app.Visible = true;

                Excel.Workbook wb = app.Workbooks.Add();
                Excel.Worksheet ws = wb.ActiveSheet;

                Excel.Range headerRange = ws.Range[ws.Cells[1, 1], ws.Cells[1, dgvMovies.Columns.Count]];
                headerRange.Font.Bold = true;
                headerRange.Interior.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.SteelBlue);
                headerRange.Font.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.White);

                for (int i = 0; i < dgvMovies.Columns.Count; i++)
                    ws.Cells[1, i + 1] = dgvMovies.Columns[i].HeaderText;

                for (int i = 0; i < dgvMovies.Rows.Count; i++)
                    for (int j = 0; j < dgvMovies.Columns.Count; j++)
                        ws.Cells[i + 2, j + 1] = dgvMovies.Rows[i].Cells[j].Value;

                for (int i = 1; i <= dgvMovies.Columns.Count; i++)
                    ((Excel.Range)ws.Columns[i]).AutoFit();

                // =========================
                // ЗБЕРІГАЄМО
                // =========================
                wb.SaveAs(savePath);
                MessageBox.Show($"Таблицю збережено:\n{savePath}", "Збережено", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excel error: " + ex.Message);
            }
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            var genreCounts = new Dictionary<string, int>();

            foreach (DataGridViewRow r in dgvMovies.Rows)
            {
                if (r.IsNewRow) continue;
                string genre = r.Cells["genre"].Value?.ToString();
                if (string.IsNullOrEmpty(genre)) continue;
                if (genreCounts.ContainsKey(genre)) genreCounts[genre]++;
                else genreCounts[genre] = 1;
            }

            if (genreCounts.Count == 0)
            {
                MessageBox.Show("Немає даних для побудови діаграми!");
                return;
            }

            var sorted = genreCounts.OrderByDescending(x => x.Value).ToList();

            // =========================
            // ІМ'Я ФАЙЛУ
            // =========================
            string dateStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            string genreLabel = cbGenre.SelectedItem?.ToString() == "All" ? "AllGenres" : cbGenre.SelectedItem?.ToString();
            string searchLabel = string.IsNullOrWhiteSpace(txtSearch.Text) ? "" : "_Search-" + txtSearch.Text.Trim();
            string fileName = $"GenreChart_{genreLabel}{searchLabel}_{dateStamp}.xlsx";
            string savePath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                fileName
            );

            Excel.Application app = new Excel.Application();
            app.Visible = true;

            Excel.Workbook wb = app.Workbooks.Add();
            Excel.Worksheet ws = wb.ActiveSheet;
            ws.Name = "Genre Chart";

            ws.Cells[1, 1] = "Genre";
            ws.Cells[1, 2] = "Number of Movies";

            Excel.Range headerRange = ws.Range[ws.Cells[1, 1], ws.Cells[1, 2]];
            headerRange.Font.Bold = true;
            headerRange.Interior.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.SteelBlue);
            headerRange.Font.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.White);

            for (int i = 0; i < sorted.Count; i++)
            {
                ws.Cells[i + 2, 1] = sorted[i].Key;
                ws.Cells[i + 2, 2] = sorted[i].Value;
            }

    ((Excel.Range)ws.Columns[1]).AutoFit();
            ((Excel.Range)ws.Columns[2]).AutoFit();

            Excel.ChartObjects chartObjects = ws.ChartObjects();
            Excel.ChartObject chartObject = chartObjects.Add(
                Left: 10, Top: (sorted.Count + 3) * 20, Width: 500, Height: 350
            );

            Excel.Chart chart = chartObject.Chart;
            Excel.Range dataRange = ws.Range[ws.Cells[1, 1], ws.Cells[sorted.Count + 1, 2]];
            chart.SetSourceData(dataRange);
            chart.ChartType = Excel.XlChartType.xlColumnClustered;
            chart.HasTitle = true;
            chart.ChartTitle.Text = "Movies by Genre";
            chart.ChartTitle.Font.Size = 14;
            chart.ChartTitle.Font.Bold = true;
            chart.HasLegend = false;

            Excel.Axis axisX = (Excel.Axis)chart.Axes(Excel.XlAxisType.xlCategory);
            axisX.HasTitle = true;
            axisX.AxisTitle.Text = "Genre";

            Excel.Axis axisY = (Excel.Axis)chart.Axes(Excel.XlAxisType.xlValue);
            axisY.HasTitle = true;
            axisY.AxisTitle.Text = "Number of Movies";
            axisY.MajorUnit = 1;

            chart.ApplyDataLabels();

            // =========================
            // ЗБЕРІГАЄМО
            // =========================
            wb.SaveAs(savePath);
            MessageBox.Show($"Діаграму збережено:\n{savePath}", "Збережено", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

    }
}
