using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace lab10
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        private Button btnOpen;
        private Button btnExportAll;
        private ListBox listSequences;
        private TextBox txtDetails;
        private Panel chartLengths;
        private List<FastaRecord> records = new();

        public MainForm()
        {
            Text = "FASTA Analyzer";
            Width = 800;
            Height = 600;

            btnOpen = new Button { Text = "Otwórz pliki FASTA...", Left = 10, Top = 10, Width = 200 };
            btnOpen.Click += BtnOpen_Click;

            btnExportAll = new Button { Text = "Eksportuj wszystkie", Left = 220, Top = 10, Width = 150 };
            btnExportAll.Click += BtnExportAll_Click;

            listSequences = new ListBox { Left = 10, Top = 50, Width = 360, Height = 480 };
            listSequences.SelectedIndexChanged += ListSequences_SelectedIndexChanged;

            txtDetails = new TextBox { Left = 380, Top = 50, Width = 390, Height = 220, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };

            // prosty wykres jako Panel
            chartLengths = new Panel { Left = 380, Top = 280, Width = 390, Height = 250, BorderStyle = BorderStyle.FixedSingle };
            chartLengths.Paint += ChartLengths_Paint;
            chartLengths.Tag = new List<(string label, int value)>();

            Controls.Add(btnOpen);
            Controls.Add(btnExportAll);
            Controls.Add(listSequences);
            Controls.Add(txtDetails);
            Controls.Add(chartLengths);
        }

        private void BtnOpen_Click(object sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog { Filter = "FASTA files|*.fasta;*.fa;*.txt|All files|*.*", Multiselect = true };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            records.Clear();
            listSequences.Items.Clear();
            foreach (var file in ofd.FileNames)
            {
                try
                {
                    var recs = FastaParser.ParseFromFile(file);
                    records.AddRange(recs);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Błąd parsowania {file}: {ex.Message}", "Błąd", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            var analyses = records.Select(r => AnalysisResult.FromFasta(r)).ToList();
            foreach (var a in analyses)
            {
                listSequences.Items.Add($"{a.Id} ({a.Length})");
            }

            // uaktualnij wykres długości
            UpdateChart(analyses);
            if (analyses.Count == 0) MessageBox.Show("Brak sekwencji w wybranych plikach.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ListSequences_SelectedIndexChanged(object sender, EventArgs e)
        {
            var idx = listSequences.SelectedIndex;
            if (idx < 0 || idx >= records.Count) return;
            var r = records[idx];
            var a = AnalysisResult.FromFasta(r);
            txtDetails.Text = a.DetailedString();
        }

        private void UpdateChart(List<AnalysisResult> analyses)
        {
            var list = (List<(string label, int value)>)chartLengths.Tag;
            list.Clear();
            foreach (var a in analyses)
            {
                list.Add((a.Id, a.Length));
            }
            chartLengths.Invalidate();
        }

        private void ChartLengths_Paint(object sender, PaintEventArgs e)
        {
            var p = (Panel)sender;
            var g = e.Graphics;
            g.Clear(System.Drawing.Color.White);
            var list = (List<(string label, int value)>)p.Tag;
            if (list.Count == 0) return;
            int max = list.Max(x => x.value);
            int margin = 10;
            int areaW = p.ClientSize.Width - margin * 2;
            int areaH = p.ClientSize.Height - margin * 2;
            int barW = Math.Max(4, areaW / list.Count - 4);
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                float h = max > 0 ? (item.value / (float)max) * areaH : 0;
                int x = margin + i * (barW + 4);
                int y = margin + (int)(areaH - h);
                g.FillRectangle(System.Drawing.Brushes.SteelBlue, x, y, barW, (int)h);
                g.DrawString(item.label, this.Font, System.Drawing.Brushes.Black, x, p.ClientSize.Height - margin - 12);
            }
        }

        private void BtnExportAll_Click(object sender, EventArgs e)
        {
            if (records.Count == 0) { MessageBox.Show("Brak danych do eksportu.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var analyses = records.Select(r => AnalysisResult.FromFasta(r)).ToList();
            using var sfd = new SaveFileDialog { Filter = "JSON file|*.json", FileName = "wynik.json" };
            if (sfd.ShowDialog() == DialogResult.OK)
            {
                Exporters.ExportToJsonFile(analyses, sfd.FileName);
            }
            using var sfd2 = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "wynik.csv" };
            if (sfd2.ShowDialog() == DialogResult.OK)
            {
                File.WriteAllText(sfd2.FileName, Exporters.ToCsv(analyses));
            }
            MessageBox.Show("Eksport zakończony.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    public class FastaRecord
    {
        public string Id { get; set; }
        public string Description { get; set; }
        public string Sequence { get; set; }
    }

    public class AnalysisResult
    {
        public string Id { get; set; }
        public int Length { get; set; }
        public double GCContent { get; set; }
        public int CodonCount { get; set; }
        public Dictionary<char, int> BaseCounts { get; set; }

        public static AnalysisResult FromFasta(FastaRecord r)
        {
            var seq = (r.Sequence ?? string.Empty).ToUpperInvariant();
            var counts = new Dictionary<char, int> { ['A'] = 0, ['T'] = 0, ['G'] = 0, ['C'] = 0 };
            foreach (var ch in seq)
            {
                if (counts.ContainsKey(ch)) counts[ch]++;
            }
            int gc = counts['G'] + counts['C'];
            return new AnalysisResult
            {
                Id = r.Id,
                Length = seq.Length,
                GCContent = seq.Length > 0 ? (double)gc / seq.Length * 100.0 : 0.0,
                CodonCount = seq.Length / 3,
                BaseCounts = counts
            };
        }

        public string DetailedString()
        {
            return $"Id: {Id}\nDługość: {Length}\nGC%: {GCContent:F2}\nKodony: {CodonCount}\nA: {BaseCounts['A']} T: {BaseCounts['T']} G: {BaseCounts['G']} C: {BaseCounts['C']}";
        }
    }

    public static class Exporters
    {
        public static string ToCsv(IEnumerable<AnalysisResult> results)
        {
            var sep = ';';
            var lines = new List<string>();
            lines.Add(string.Join(sep, new[] { "Id", "Length", "GC%", "CodonCount", "A", "T", "G", "C" }));
            foreach (var r in results)
            {
                lines.Add(string.Join(sep, new[] {
                    Escape(r.Id, sep),
                    r.Length.ToString(),
                    r.GCContent.ToString("F2"),
                    r.CodonCount.ToString(),
                    r.BaseCounts['A'].ToString(),
                    r.BaseCounts['T'].ToString(),
                    r.BaseCounts['G'].ToString(),
                    r.BaseCounts['C'].ToString()
                }));
            }
            return string.Join(Environment.NewLine, lines);
        }

        static string Escape(string s, char separator)
        {
            if (s == null) return string.Empty;
            if (s.Contains(separator) || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            {
                return '"' + s.Replace("\"", "\"\"") + '"';
            }
            return s;
        }

        public static void ExportToJsonFile(IEnumerable<AnalysisResult> results, string path)
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            var text = JsonSerializer.Serialize(results, opts);
            File.WriteAllText(path, text);
        }
    }

    public static class FastaParser
    {
        public static List<FastaRecord> ParseFromFile(string path)
        {
            var lines = File.ReadAllLines(path);
            return Parse(lines);
        }

        public static List<FastaRecord> Parse(string[] lines)
        {
            var list = new List<FastaRecord>();
            FastaRecord current = null;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith(">"))
                {
                    if (current != null) list.Add(current);
                    var header = line.Substring(1).Trim();
                    var parts = header.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    current = new FastaRecord { Id = parts.Length > 0 ? parts[0] : header, Description = parts.Length > 1 ? parts[1] : string.Empty, Sequence = string.Empty };
                }
                else
                {
                    if (current == null) throw new FormatException("Sekwencja bez nagłówka FASTA");
                    current.Sequence += line;
                }
            }
            if (current != null) list.Add(current);
            return list;
        }

        public static bool TryParse(string[] lines, out List<FastaRecord> records, out string error)
        {
            records = new List<FastaRecord>();
            error = null;
            try
            {
                records = Parse(lines);
                // dodatkowa walidacja: każdy rekord ma co najmniej 1 nukleotyd
                foreach (var r in records)
                {
                    if (string.IsNullOrWhiteSpace(r.Sequence))
                    {
                        error = $"Rekord {r.Id} ma pustą sekwencję.";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void ValidateLines(string[] lines)
        {
            // prosty walidator: sprawdź, czy pierwszy nie-pusty wiersz zaczyna się od '>' i czy nie ma sekwencji bez nagłówka
            bool seenHeader = false;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith(">"))
                {
                    seenHeader = true;
                }
                else
                {
                    if (!seenHeader) throw new FormatException("Plik FASTA nie zawiera nagłówka przed sekwencją.");
                }
            }
        }
    }
}
