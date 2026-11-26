using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using BtbSimulator.Core;

namespace BtbSimulator.UI
{
    public sealed class MainForm : Form
    {
        // ---------------- date
        private readonly List<Trace> _traces = new();
        private readonly Dictionary<string, BtbSimulation> _lastSims = new();
        private List<SimResult> _lastResults = new();
        private Automaton _automaton = Automaton.Parse(Automaton.TwoBitDefault);

        // ---------------- controale configurare
        private CheckedListBox clbTraces = null!;
        private ComboBox cmbAddrFormat = null!, cmbArch = null!, cmbSize = null!, cmbAutomaton = null!, cmbInitState = null!;
        private CheckBox chkUseTag = null!, chkOnlyTaken = null!;
        private TextBox txtAutomatonTable = null!;
        private Button btnRun = null!;
        private Panel leftPanel = null!;

        // ---------------- tab-uri
        private TabControl tabs = null!;
        private DataGridView gridResults = null!;
        private Label lblResultsInfo = null!;
        private ComboBox cmbBtbBench = null!;
        private DataGridView gridBtb = null!;
        private Label lblBtbInfo = null!;

        // pas cu pas
        private ComboBox cmbStepTrace = null!;
        private TextBox txtStep = null!;
        private ListView lvSteps = null!;
        private DataGridView gridStepBtb = null!;
        private Label lblStepStats = null!;
        private BtbSimulation? _stepSim;
        private Trace? _stepTrace;
        private int _stepPos;

        // grafice
        private ChartControl chart = null!;
        private TextBox txtSizes = null!;
        private CheckBox chkPerBench = null!, chkYZero = null!;

        private ToolStripStatusLabel status = null!;
        private ToolStripProgressBar progress = null!;

        public MainForm()
        {
            Text = "Simulator BTB - predictia salturilor (Tema B.1)";
            Width = 1280; Height = 820;
            MinimumSize = new Size(1000, 650);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);

            // ordinea conteaza la Dock: Fill primul, bara de stare ultima
            BuildTabs();
            BuildLeftPanel();
            BuildStatusBar();
            ApplyAutomaton();
        }

        // =====================================================================================
        //  CONSTRUIRE INTERFATA
        // =====================================================================================

        private void BuildStatusBar()
        {
            var ss = new StatusStrip();
            status = new ToolStripStatusLabel("Incarcati fisiere .tra sau trace-urile de test.") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            progress = new ToolStripProgressBar { Visible = false, Width = 200 };
            ss.Items.Add(status);
            ss.Items.Add(progress);
            Controls.Add(ss);
        }

        private static GroupBox Group(string text, int height)
        {
            return new GroupBox { Text = text, Dock = DockStyle.Top, Height = height, Padding = new Padding(8, 4, 8, 6) };
        }

        private static Label Lbl(string t, int x, int y) => new Label { Text = t, Left = x, Top = y + 3, AutoSize = true };

        private void BuildLeftPanel()
        {
            leftPanel = new Panel { Dock = DockStyle.Left, Width = 320, AutoScroll = true, Padding = new Padding(6) };

            // --- benchmark-uri
            var gTr = Group("1. Benchmark-uri (fisiere trace .tra)", 270);
            clbTraces = new CheckedListBox { Left = 10, Top = 22, Width = 290, Height = 140, CheckOnClick = true, IntegralHeight = false };
            var bLoad = new Button { Text = "Incarca .tra...", Left = 10, Top = 168, Width = 105, Height = 27 };
            var bSynth = new Button { Text = "Trace-uri test", Left = 120, Top = 168, Width = 100, Height = 27 };
            var bRemove = new Button { Text = "Sterge", Left = 225, Top = 168, Width = 75, Height = 27 };
            var bAll = new Button { Text = "Bifeaza tot", Left = 10, Top = 199, Width = 105, Height = 25 };
            var bNone = new Button { Text = "Debifeaza", Left = 120, Top = 199, Width = 100, Height = 25 };
            gTr.Controls.Add(Lbl("Adrese:", 10, 232));
            cmbAddrFormat = new ComboBox { Left = 70, Top = 232, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAddrFormat.Items.AddRange(new object[] { "Auto-detectare", "Zecimal", "Hexazecimal" });
            cmbAddrFormat.SelectedIndex = 0;
            bLoad.Click += (s, e) => LoadTraces();
            bSynth.Click += (s, e) => AddSyntheticTraces();
            bRemove.Click += (s, e) => RemoveSelectedTrace();
            bAll.Click += (s, e) => { for (int i = 0; i < clbTraces.Items.Count; i++) clbTraces.SetItemChecked(i, true); };
            bNone.Click += (s, e) => { for (int i = 0; i < clbTraces.Items.Count; i++) clbTraces.SetItemChecked(i, false); };
            gTr.Controls.AddRange(new Control[] { clbTraces, bLoad, bSynth, bRemove, bAll, bNone, cmbAddrFormat });

            // --- BTB
            var gBtb = Group("2. Structura BTB", 150);
            gBtb.Controls.Add(Lbl("Arhitectura:", 10, 24));
            cmbArch = new ComboBox { Left = 105, Top = 24, Width = 195, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbArch.Items.AddRange(new object[] { "Complet asociativ (LRU)", "Mapat direct" });
            cmbArch.SelectedIndex = 0;
            gBtb.Controls.Add(Lbl("Nr. intrari:", 10, 56));
            cmbSize = new ComboBox { Left = 105, Top = 56, Width = 100 };
            foreach (var s in new[] { 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096 }) cmbSize.Items.Add(s.ToString());
            cmbSize.Text = "64";
            chkUseTag = new CheckBox { Text = "Mapat direct: compara PC-ul (tag)", Left = 10, Top = 88, Width = 290, Checked = true };
            chkOnlyTaken = new CheckBox { Text = "Aloca intrare doar pt. salturi efectuate", Left = 10, Top = 112, Width = 290 };
            cmbArch.SelectedIndexChanged += (s, e) => chkUseTag.Enabled = cmbArch.SelectedIndex == 1;
            chkUseTag.Enabled = false;
            gBtb.Controls.AddRange(new Control[] { cmbArch, cmbSize, chkUseTag, chkOnlyTaken });

            // --- automat
            var gFsm = Group("3. Automat de predictie", 245);
            gFsm.Controls.Add(Lbl("Automat:", 10, 24));
            cmbAutomaton = new ComboBox { Left = 75, Top = 24, Width = 150 };
            cmbAutomaton.Items.AddRange(new object[] { Automaton.TwoBitDefault, Automaton.OneBitDefault });
            cmbAutomaton.Text = Automaton.TwoBitDefault;
            var bApply = new Button { Text = "Aplica", Left = 230, Top = 22, Width = 70, Height = 26 };
            bApply.Click += (s, e) => ApplyAutomaton();
            cmbAutomaton.SelectedIndexChanged += (s, e) => ApplyAutomaton();
            cmbAutomaton.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { ApplyAutomaton(); e.SuppressKeyPress = true; } };
            gFsm.Controls.Add(Lbl("Stare initiala:", 10, 56));
            cmbInitState = new ComboBox { Left = 105, Top = 56, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            txtAutomatonTable = new TextBox
            {
                Left = 10, Top = 88, Width = 290, Height = 145, Multiline = true, ReadOnly = true,
                Font = new Font(FontFamily.GenericMonospace, 8.5f), ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(248, 248, 248)
            };
            gFsm.Controls.AddRange(new Control[] { cmbAutomaton, bApply, cmbInitState, txtAutomatonTable });

            // --- run
            var pRun = new Panel { Dock = DockStyle.Top, Height = 56 };
            btnRun = new Button
            {
                Text = "SIMULEAZA (benchmark-urile bifate)", Left = 4, Top = 10, Width = 296, Height = 38,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold), BackColor = Color.FromArgb(0, 120, 215), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnRun.Click += async (s, e) => await RunSimulation();
            pRun.Controls.Add(btnRun);

            // ordinea de adaugare (Dock=Top) e inversa
            leftPanel.Controls.Add(pRun);
            leftPanel.Controls.Add(gFsm);
            leftPanel.Controls.Add(gBtb);
            leftPanel.Controls.Add(gTr);
            Controls.Add(leftPanel);
        }

        private void BuildTabs()
        {
            tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildResultsTab());
            tabs.TabPages.Add(BuildBtbTab());
            tabs.TabPages.Add(BuildStepTab());
            tabs.TabPages.Add(BuildChartsTab());
            tabs.TabPages.Add(BuildHelpTab());
            Controls.Add(tabs);
        }

        private static DataGridView NewGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None, AllowUserToResizeRows = false
            };
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(245, 248, 252);
            return g;
        }

        private TabPage BuildResultsTab()
        {
            var tp = new TabPage("Rezultate");
            gridResults = NewGrid();
            foreach (var (name, header) in new[]
            {
                ("bench","Benchmark"),("total","Total salturi"),("taken","% efectuate"),("corr","Corecte"),
                ("inc","Incorecte"),("wt","Incorecte (adresa)"),("ap","Ap corecte [%]"),("incp","Incorecte [%]"),
                ("wtp","Interferente adresa [%]"),("hit","Hit BTB [%]"),("ev","Evacuari")
            })
                gridResults.Columns.Add(name, header);
            gridResults.Columns["bench"]!.FillWeight = 140;

            var top = new Panel { Dock = DockStyle.Top, Height = 40 };
            lblResultsInfo = new Label { Left = 6, Top = 12, AutoSize = true, Text = "Nicio simulare rulata inca." };
            var bCsv = new Button { Text = "Export CSV...", Width = 110, Height = 27, Top = 6, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            bCsv.Left = 2000; // pozitionat la redimensionare
            top.Resize += (s, e) => bCsv.Left = top.Width - bCsv.Width - 8;
            bCsv.Click += (s, e) => ExportCsv();
            top.Controls.Add(lblResultsInfo);
            top.Controls.Add(bCsv);

            tp.Controls.Add(gridResults);
            tp.Controls.Add(top);
            return tp;
        }

        private TabPage BuildBtbTab()
        {
            var tp = new TabPage("Continut BTB");
            var top = new Panel { Dock = DockStyle.Top, Height = 40 };
            top.Controls.Add(Lbl("Benchmark:", 6, 10));
            cmbBtbBench = new ComboBox { Left = 85, Top = 9, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbBtbBench.SelectedIndexChanged += (s, e) => ShowBtbContents();
            lblBtbInfo = new Label { Left = 300, Top = 13, AutoSize = true };
            top.Controls.AddRange(new Control[] { cmbBtbBench, lblBtbInfo });
            gridBtb = NewGrid();
            SetupBtbColumns(gridBtb);
            tp.Controls.Add(gridBtb);
            tp.Controls.Add(top);
            return tp;
        }

        private static void SetupBtbColumns(DataGridView g)
        {
            g.Columns.Clear();
            g.Columns.Add("idx", "Index");
            g.Columns.Add("v", "V");
            g.Columns.Add("pc", "PC instr. de branch");
            g.Columns.Add("next", "Next PC (prezis)");
            g.Columns.Add("st", "Stare automat");
            g.Columns.Add("pred", "Predictie");
            g.Columns.Add("lru", "LRU (0 = cel mai recent)");
            g.Columns["idx"]!.FillWeight = 50;
            g.Columns["v"]!.FillWeight = 30;
        }

        private TabPage BuildStepTab()
        {
            var tp = new TabPage("Pas cu pas");
            var top = new Panel { Dock = DockStyle.Top, Height = 42 };
            top.Controls.Add(Lbl("Benchmark:", 6, 11));
            cmbStepTrace = new ComboBox { Left = 85, Top = 10, Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
            var bReset = new Button { Text = "Reset", Left = 265, Top = 8, Width = 70, Height = 27 };
            var b1 = new Button { Text = "Pas >", Left = 340, Top = 8, Width = 65, Height = 27 };
            var b10 = new Button { Text = "+10", Left = 410, Top = 8, Width = 55, Height = 27 };
            var b100 = new Button { Text = "+100", Left = 470, Top = 8, Width = 55, Height = 27 };
            var bEnd = new Button { Text = "Pana la final", Left = 530, Top = 8, Width = 100, Height = 27 };
            lblStepStats = new Label { Left = 640, Top = 13, AutoSize = true };
            bReset.Click += (s, e) => StepReset();
            b1.Click += (s, e) => StepRun(1);
            b10.Click += (s, e) => StepRun(10);
            b100.Click += (s, e) => StepRun(100);
            bEnd.Click += (s, e) => StepRun(int.MaxValue);
            top.Controls.AddRange(new Control[] { cmbStepTrace, bReset, b1, b10, b100, bEnd, lblStepStats });

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
            var leftSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };

            txtStep = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, Font = new Font(FontFamily.GenericMonospace, 9.5f),
                BackColor = Color.FromArgb(250, 250, 240), ScrollBars = ScrollBars.Vertical,
                Text = "Alegeti benchmark-ul si apasati Reset, apoi Pas."
            };
            lvSteps = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            foreach (var (h, w) in new[] { ("#", 55), ("Tip", 40), ("PC", 70), ("Dest", 70), ("BTB", 45), ("Prezis", 90), ("Rezultat", 120) })
                lvSteps.Columns.Add(h, w);

            leftSplit.Panel1.Controls.Add(txtStep);
            leftSplit.Panel2.Controls.Add(lvSteps);
            gridStepBtb = NewGrid();
            SetupBtbColumns(gridStepBtb);
            split.Panel1.Controls.Add(leftSplit);
            split.Panel2.Controls.Add(gridStepBtb);

            tp.Controls.Add(split);
            tp.Controls.Add(top);
            tp.Layout += (s, e) =>
            {
                if (split.Width > 400 && split.SplitterDistance < 100) split.SplitterDistance = split.Width / 2;
                if (leftSplit.Height > 200 && leftSplit.SplitterDistance < 100) leftSplit.SplitterDistance = 230;
            };
            return tp;
        }

        private TabPage BuildChartsTab()
        {
            var tp = new TabPage("Grafice");
            var top = new Panel { Dock = DockStyle.Top, Height = 74 };
            var bArch = new Button { Text = "Ap = f(tip arhitectura)", Left = 6, Top = 6, Width = 165, Height = 28 };
            var bSize = new Button { Text = "Ap = f(dim. tabelei)", Left = 176, Top = 6, Width = 150, Height = 28 };
            var bFsm = new Button { Text = "Ap = f(tip automat)", Left = 331, Top = 6, Width = 150, Height = 28 };
            var bBreak = new Button { Text = "Defalcare predictii", Left = 486, Top = 6, Width = 140, Height = 28 };
            var bPng = new Button { Text = "Salveaza PNG...", Left = 631, Top = 6, Width = 120, Height = 28 };
            top.Controls.Add(Lbl("Dimensiuni (pt. Ap=f(dim)):", 6, 42));
            txtSizes = new TextBox { Left = 175, Top = 42, Width = 260, Text = "4,8,16,32,64,128,256,512,1024" };
            chkPerBench = new CheckBox { Text = "Pe fiecare benchmark", Left = 450, Top = 42, Width = 160, Checked = false };
            chkYZero = new CheckBox { Text = "Axa Y de la 0", Left = 615, Top = 42, Width = 120 };
            chkYZero.CheckedChanged += (s, e) => { chart.YFromZero = chkYZero.Checked; chart.Invalidate(); };
            bArch.Click += async (s, e) => await ChartArch();
            bSize.Click += async (s, e) => await ChartSize();
            bFsm.Click += async (s, e) => await ChartAutomaton();
            bBreak.Click += async (s, e) => await ChartBreakdown();
            bPng.Click += (s, e) => SaveChart();
            top.Controls.AddRange(new Control[] { bArch, bSize, bFsm, bBreak, bPng, txtSizes, chkPerBench, chkYZero });
            chart = new ChartControl { Dock = DockStyle.Fill };
            tp.Controls.Add(chart);
            tp.Controls.Add(top);
            return tp;
        }

        private TabPage BuildHelpTab()
        {
            var tp = new TabPage("Ajutor");
            var t = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 10f), BackColor = Color.White, Text = HelpText.Replace("\n", "\r\n")
            };
            tp.Controls.Add(t);
            return tp;
        }

        private const string HelpText =
@"SIMULATOR BTB (Branch Target Buffer) - Tema B.1

FORMATUL TRACE-URILOR (*.tra)
Fiecare linie: <TipBr AdrCrt AdrDest>, de ex.  BT 12 30
  primul caracter: B = saltul se face, N = saltul nu se face
  al doilea: T/F = salt conditionat, S = call, M = return, R = salt neconditionat
Liniile care nu respecta formatul sunt ignorate (numarul lor este afisat la incarcare).
Adresele sunt citite in zecimal; daca fisierul contine cifre hexa (a-f) sau prefix 0x, se citesc in hexa (se poate forta din lista 'Adrese').

FUNCTIONARE
Pentru fiecare salt din trace:
  1. Se cauta PC-ul in BTB.
     - mapat direct: index = PC mod N; hit daca intrarea e valida si (optional) PC-ul memorat = PC.
     - complet asociativ: se compara PC-ul cu toate intrarile.
  2. MISS -> instructiunea nu e prezisa ca salt (se continua secvential = predictie 'nu se face').
     HIT  -> predictia = iesirea automatului din starea memorata; daca e 'se face', PC-ul urmator prezis = Next PC.
  3. Clasificare:
     - CORECTA: directia prezisa = directia reala si (daca se face) Next PC = adresa reala;
     - INCORECTA: directia prezisa e gresita;
     - INCORECTA DATORITA ADRESEI: s-a prezis corect ca se face, dar adresa din tabela e gresita
       (interferenta intre salturi, return-uri cu destinatii diferite etc.).
  4. Actualizare: la miss se aloca o intrare (la complet asociativ se evacueaza intrarea LRU,
     la mapat direct se suprascrie intrarea de la index) cu Next PC = 0 si starea initiala a automatului.
     Apoi: starea automatului trece in starea urmatoare pentru intrarea reala (1 = se face, 0 = nu),
     Next PC = adresa destinatie (doar daca saltul s-a facut), iar intrarea devine cea mai recent folosita (LRU).

AUTOMATUL DE PREDICTIE
Sirul 'BCBAADCD:12': inainte de ':' tranzitiile (A cu intrare 0, A cu intrare 1, B cu 0, B cu 1, ...),
dupa ':' un numar zecimal ale carui biti dau predictia fiecarei stari (bitul 0 -> A, bitul 1 -> B, ...).
12 = 1100b => A:0, B:0, C:1, D:1.  Automatul pe 1 bit: ABAB:2 => A:0, B:1.
Se poate introduce orice automat (pana la 26 de stari).

OPTIUNI
- 'Mapat direct: compara PC-ul (tag)': daca e debifat, BTB-ul mapat direct nu verifica PC-ul, deci
  doua salturi cu acelasi index isi folosesc reciproc intrarea (aliasing) -> apar interferente de adresa.
- 'Aloca intrare doar pt. salturi efectuate': salturile care nu se fac nu ocupa loc in BTB pana nu se fac.

GRAFICE
- Ap = f(tip arhitectura): mapat direct vs complet asociativ, la dimensiunea aleasa.
- Ap = f(dim. tabelei): acuratetea pentru dimensiunile din lista, ambele arhitecturi (media benchmark-urilor bifate,
  sau fiecare benchmark daca e bifat 'Pe fiecare benchmark').
- Ap = f(tip automat): automatul pe 2 biti BCBAADCD:12 vs automatul pe 1 bit ABAB:2 (si automatul curent, daca e altul).
- Defalcare predictii: procentul de predictii corecte / incorecte / incorecte datorita adresei.
Media se calculeaza ca medie aritmetica a acuratetii benchmark-urilor.

TRACE-URI DE TEST
Butonul 'Trace-uri test' genereaza trace-uri in acelasi format din programe executate efectiv
(bubble sort, Hanoi, dame, permutari, matrici, quicksort). Pentru rezultatele din referat folositi
fisierele .tra Stanford de la laborator (Incarca .tra...).";

        // =====================================================================================
        //  TRACE-URI
        // =====================================================================================

        private void LoadTraces()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Alegeti fisierele trace", Multiselect = true,
                Filter = "Fisiere trace (*.tra)|*.tra|Toate fisierele (*.*)|*.*"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            var fmt = (AddressFormat)cmbAddrFormat.SelectedIndex;
            var msgs = new StringBuilder();
            foreach (var f in ofd.FileNames)
            {
                try
                {
                    var t = Trace.Load(f, fmt);
                    if (t.Branches.Count == 0) { msgs.AppendLine($"{Path.GetFileName(f)}: nu contine salturi recunoscute."); continue; }
                    AddTrace(t);
                    msgs.AppendLine($"{Path.GetFileName(f)}: {t.Branches.Count:N0} salturi ({(t.ParsedAsHex ? "hexa" : "zecimal")})" +
                                    (t.SkippedLines > 0 ? $", {t.SkippedLines} linii ignorate" : ""));
                }
                catch (Exception ex) { msgs.AppendLine($"{Path.GetFileName(f)}: eroare - {ex.Message}"); }
            }
            status.Text = "Incarcat: " + msgs.ToString().Replace(Environment.NewLine, "  |  ");
            if (msgs.ToString().Contains("eroare") || msgs.ToString().Contains("nu contine"))
                MessageBox.Show(this, msgs.ToString(), "Incarcare trace-uri", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void AddSyntheticTraces()
        {
            foreach (var t in SyntheticTraces.All()) AddTrace(t);
            status.Text = "Au fost adaugate trace-urile de test (generate din programe: bubble, hanoi, queens, perm, matrix, quicksort).";
        }

        private void AddTrace(Trace t)
        {
            int existing = _traces.FindIndex(x => x.Name == t.Name && x.IsSynthetic == t.IsSynthetic);
            if (existing >= 0)
            {
                _traces[existing] = t;
                clbTraces.Items[existing] = TraceLabel(t);
                return;
            }
            _traces.Add(t);
            clbTraces.Items.Add(TraceLabel(t), true);
            RefreshStepTraceList();
        }

        private static string TraceLabel(Trace t) => $"{t} - {t.Branches.Count:N0} salturi";

        private void RemoveSelectedTrace()
        {
            int i = clbTraces.SelectedIndex;
            if (i < 0) return;
            _traces.RemoveAt(i);
            clbTraces.Items.RemoveAt(i);
            RefreshStepTraceList();
        }

        private void RefreshStepTraceList()
        {
            var sel = cmbStepTrace.SelectedItem as Trace;
            cmbStepTrace.Items.Clear();
            foreach (var t in _traces) cmbStepTrace.Items.Add(t);
            if (sel != null && _traces.Contains(sel)) cmbStepTrace.SelectedItem = sel;
            else if (cmbStepTrace.Items.Count > 0) cmbStepTrace.SelectedIndex = 0;
        }

        private List<Trace> CheckedTraces()
        {
            var list = new List<Trace>();
            for (int i = 0; i < clbTraces.Items.Count; i++)
                if (clbTraces.GetItemChecked(i)) list.Add(_traces[i]);
            return list;
        }

        // =====================================================================================
        //  CONFIGURARE
        // =====================================================================================

        private bool ApplyAutomaton()
        {
            try
            {
                var a = Automaton.Parse(cmbAutomaton.Text);
                _automaton = a;
                int prev = cmbInitState.SelectedIndex;
                cmbInitState.Items.Clear();
                for (int i = 0; i < a.StateCount; i++)
                    cmbInitState.Items.Add($"{Automaton.StateName(i)} (prezice {(a.Predict(i) ? 1 : 0)})");
                cmbInitState.SelectedIndex = prev >= 0 && prev < a.StateCount ? prev : 0;
                txtAutomatonTable.Text = a.Describe().Replace("\n", "\r\n").Replace("\r\r", "\r");
                return true;
            }
            catch (FormatException ex)
            {
                txtAutomatonTable.Text = "EROARE: " + ex.Message;
                return false;
            }
        }

        private SimConfig? ReadConfig(bool showErrors = true)
        {
            if (!ApplyAutomaton())
            {
                if (showErrors) MessageBox.Show(this, txtAutomatonTable.Text, "Automat invalid", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (!int.TryParse(cmbSize.Text.Trim(), out int size) || size < 1 || size > 1_000_000)
            {
                if (showErrors) MessageBox.Show(this, "Numarul de intrari trebuie sa fie un intreg intre 1 si 1000000.", "Dimensiune invalida",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            return new SimConfig
            {
                Type = cmbArch.SelectedIndex == 1 ? BtbType.DirectMapped : BtbType.FullyAssociative,
                Size = size,
                Automaton = _automaton,
                InitialState = Math.Max(0, cmbInitState.SelectedIndex),
                AllocateOnlyTaken = chkOnlyTaken.Checked,
                DirectMappedUseTag = chkUseTag.Checked
            };
        }

        private bool CheckTraces(out List<Trace> traces)
        {
            traces = CheckedTraces();
            if (traces.Count > 0) return true;
            MessageBox.Show(this, "Bifati cel putin un benchmark (incarcati fisiere .tra sau apasati 'Trace-uri test').",
                "Niciun benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        private void SetBusy(bool busy, string text = "")
        {
            leftPanel.Enabled = !busy;
            tabs.Enabled = !busy;
            progress.Visible = busy;
            progress.Style = ProgressBarStyle.Marquee;
            if (text != "") status.Text = text;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        // =====================================================================================
        //  SIMULARE
        // =====================================================================================

        private async Task RunSimulation()
        {
            if (!CheckTraces(out var traces)) return;
            var cfg = ReadConfig();
            if (cfg == null) return;

            SetBusy(true, "Simulare in curs...");
            try
            {
                var sims = await Task.Run(() => traces.AsParallel().AsOrdered()
                    .Select(t => BtbSimulation.RunFull(cfg.Clone(), t)).ToList());

                _lastSims.Clear();
                foreach (var s in sims) _lastSims[s.Result.Benchmark] = s;
                _lastResults = sims.Select(s => s.Result).ToList();
                ShowResults(cfg);
                cmbBtbBench.Items.Clear();
                foreach (var s in sims) cmbBtbBench.Items.Add(s.Result.Benchmark);
                if (cmbBtbBench.Items.Count > 0) cmbBtbBench.SelectedIndex = 0;
                tabs.SelectedIndex = 0;
                status.Text = $"Simulare terminata: {cfg}. Media Ap = {BtbSimulation.MeanAp(_lastResults):F2}%";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Eroare", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SetBusy(false); }
        }

        private void ShowResults(SimConfig cfg)
        {
            gridResults.Rows.Clear();
            foreach (var r in _lastResults) AddResultRow(r.Benchmark, r);

            if (_lastResults.Count > 1)
            {
                var sum = new SimResult { Benchmark = "TOTAL (cumulat)" };
                foreach (var r in _lastResults)
                {
                    sum.Total += r.Total; sum.Taken += r.Taken; sum.Correct += r.Correct; sum.Incorrect += r.Incorrect;
                    sum.WrongTarget += r.WrongTarget; sum.BtbHits += r.BtbHits; sum.Evictions += r.Evictions;
                }
                int i = AddResultRow(sum.Benchmark, sum);
                gridResults.Rows[i].DefaultCellStyle.Font = new Font(gridResults.Font, FontStyle.Bold);
                int j = gridResults.Rows.Add("MEDIA aritmetica", "", "", "", "", "",
                    BtbSimulation.MeanAp(_lastResults).ToString("F2"),
                    _lastResults.Average(r => r.IncorrectPct).ToString("F2"),
                    _lastResults.Average(r => r.WrongTargetPct).ToString("F2"),
                    _lastResults.Average(r => r.HitRate).ToString("F2"), "");
                gridResults.Rows[j].DefaultCellStyle.Font = new Font(gridResults.Font, FontStyle.Bold);
                gridResults.Rows[j].DefaultCellStyle.BackColor = Color.FromArgb(255, 250, 220);
            }
            lblResultsInfo.Text = "Configuratie: " + cfg;
        }

        private int AddResultRow(string name, SimResult r)
        {
            double takenPct = r.Total == 0 ? 0 : 100.0 * r.Taken / r.Total;
            return gridResults.Rows.Add(name, r.Total.ToString("N0"), takenPct.ToString("F2"), r.Correct.ToString("N0"),
                r.Incorrect.ToString("N0"), r.WrongTarget.ToString("N0"), r.Ap.ToString("F2"), r.IncorrectPct.ToString("F2"),
                r.WrongTargetPct.ToString("F2"), r.HitRate.ToString("F2"), r.Evictions.ToString("N0"));
        }

        private void ShowBtbContents()
        {
            if (cmbBtbBench.SelectedItem is not string name || !_lastSims.TryGetValue(name, out var sim)) return;
            FillBtbGrid(gridBtb, sim, -1, 5000);
            lblBtbInfo.Text = $"{sim.Config.ArchName}, {sim.Btb.Size} intrari, {sim.Btb.ValidCount} valide, {sim.Btb.Evictions:N0} evacuari" +
                              (sim.Btb.Size > 5000 ? " (se afiseaza primele 5000)" : "");
        }

        private static void FillBtbGrid(DataGridView g, BtbSimulation sim, int highlight, int maxRows)
        {
            g.SuspendLayout();
            g.Rows.Clear();
            var btb = sim.Btb;
            bool fa = btb.Type == BtbType.FullyAssociative;
            // rang LRU calculat o singura data (sortare dupa LastUse)
            var rank = new int[btb.Size];
            var order = Enumerable.Range(0, btb.Size).Where(i => btb.Entries[i].Valid)
                                  .OrderByDescending(i => btb.Entries[i].LastUse).ToList();
            for (int k = 0; k < order.Count; k++) rank[order[k]] = k;

            int n = Math.Min(btb.Size, maxRows);
            for (int i = 0; i < n; i++)
            {
                var e = btb.Entries[i];
                int r = g.Rows.Add(i, e.Valid ? 1 : 0, e.Valid ? e.Pc.ToString() : "-", e.NextPc,
                    Automaton.StateName(e.State) + (e.Valid ? "" : " (init)"),
                    e.Valid ? (sim.Config.Automaton.Predict(e.State) ? "1 (se face)" : "0 (nu se face)") : "-",
                    e.Valid ? (fa ? rank[i].ToString() : "n/a") : "-");
                if (!e.Valid) g.Rows[r].DefaultCellStyle.ForeColor = Color.Gray;
                if (i == highlight) g.Rows[r].DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 150);
            }
            g.ResumeLayout();
            if (highlight >= 0 && highlight < g.Rows.Count)
            {
                g.ClearSelection();
                g.FirstDisplayedScrollingRowIndex = Math.Max(0, highlight - 3);
            }
        }

        // =====================================================================================
        //  PAS CU PAS
        // =====================================================================================

        private void StepReset()
        {
            if (cmbStepTrace.SelectedItem is not Trace t)
            {
                MessageBox.Show(this, "Incarcati intai un benchmark.", "Pas cu pas", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var cfg = ReadConfig();
            if (cfg == null) return;
            _stepTrace = t;
            _stepSim = new BtbSimulation(cfg, t.Name);
            _stepPos = 0;
            lvSteps.Items.Clear();
            txtStep.Text = $"Simulare noua: {t}\r\n{cfg}\r\n\r\nApasati 'Pas >' pentru urmatorul salt.";
            FillBtbGrid(gridStepBtb, _stepSim, -1, 2000);
            UpdateStepStats();
        }

        private void StepRun(int count)
        {
            if (_stepSim == null || _stepTrace == null || _stepTrace != cmbStepTrace.SelectedItem as Trace) StepReset();
            if (_stepSim == null || _stepTrace == null) return;
            var list = _stepTrace.Branches;
            if (_stepPos >= list.Count) { status.Text = "S-a ajuns la finalul trace-ului."; return; }

            StepInfo? last = null;
            lvSteps.BeginUpdate();
            int end = (int)Math.Min((long)_stepPos + count, list.Count);
            for (; _stepPos < end; _stepPos++)
            {
                var b = list[_stepPos];
                last = _stepSim.Step(in b);
                if (end - _stepPos <= 300) AddStepLog(last);   // nu umplem lista cu milioane de linii
            }
            while (lvSteps.Items.Count > 2000) lvSteps.Items.RemoveAt(0);
            lvSteps.EndUpdate();
            if (lvSteps.Items.Count > 0) lvSteps.EnsureVisible(lvSteps.Items.Count - 1);

            if (last != null)
            {
                txtStep.Text = DescribeStep(last, _stepSim.Config);
                FillBtbGrid(gridStepBtb, _stepSim, last.Index, 2000);
            }
            UpdateStepStats();
        }

        private void AddStepLog(StepInfo s)
        {
            var it = new ListViewItem(new[]
            {
                s.Number.ToString(), s.Branch.Code, s.Branch.Pc.ToString(), s.Branch.Target.ToString(),
                s.Hit ? "hit" : "miss",
                s.PredictedTaken ? $"se face->{s.PredictedTarget}" : "nu se face",
                OutcomeText(s.Outcome)
            });
            it.BackColor = s.Outcome switch
            {
                Outcome.Correct => Color.FromArgb(225, 245, 225),
                Outcome.Incorrect => Color.FromArgb(250, 220, 220),
                _ => Color.FromArgb(255, 238, 200)
            };
            lvSteps.Items.Add(it);
        }

        private static string OutcomeText(Outcome o) => o switch
        {
            Outcome.Correct => "corecta",
            Outcome.Incorrect => "incorecta",
            _ => "incorecta (adresa)"
        };

        private static string DescribeStep(StepInfo s, SimConfig cfg)
        {
            var b = s.Branch;
            var sb = new StringBuilder();
            sb.AppendLine($"Saltul nr. {s.Number}:  {b.Code} {b.Pc} {b.Target}   ({b.KindName}, {(b.Taken ? "SE FACE" : "NU se face")})");
            sb.AppendLine();
            if (cfg.Type == BtbType.DirectMapped)
                sb.AppendLine($"Cautare in BTB: index = {b.Pc} mod {cfg.Size} = {(((b.Pc % cfg.Size) + cfg.Size) % cfg.Size)}");
            else
                sb.AppendLine($"Cautare in BTB: se compara PC={b.Pc} cu toate intrarile");
            if (s.Hit)
                sb.AppendLine($"  HIT  -> stare {Automaton.StateName(s.OldState)}, predictie: " +
                              (s.PredictedTaken ? $"se face, next PC prezis = {s.PredictedTarget}" : "nu se face"));
            else
                sb.AppendLine("  MISS -> nu e prezis ca salt, se continua secvential (prezis: nu se face)");
            sb.AppendLine();
            sb.AppendLine("Rezultat predictie: " + OutcomeText(s.Outcome).ToUpperInvariant());
            sb.AppendLine();
            sb.AppendLine("Actualizare:");
            if (s.Allocated)
                sb.AppendLine($"  intrare noua la index {s.Index} (stare initiala {Automaton.StateName(cfg.InitialState)})" +
                              (s.EvictedPc.HasValue ? $", evacuat saltul de la PC={s.EvictedPc}" +
                                                      (cfg.Type == BtbType.FullyAssociative ? " (LRU)" : "") : ""));
            if (s.Index >= 0)
            {
                sb.AppendLine($"  automat: {Automaton.StateName(s.OldState)} --intrare {(b.Taken ? 1 : 0)}--> {Automaton.StateName(s.NewState)}");
                if (b.Taken) sb.AppendLine($"  Next PC = {b.Target}");
                sb.AppendLine($"  intrarea {s.Index} devine cea mai recent folosita");
            }
            else sb.AppendLine("  nicio intrare alocata (salt care nu se face)");
            return sb.ToString().Replace("\n", "\r\n").Replace("\r\r", "\r");
        }

        private void UpdateStepStats()
        {
            if (_stepSim == null || _stepTrace == null) { lblStepStats.Text = ""; return; }
            var r = _stepSim.Result;
            lblStepStats.Text = $"{_stepPos:N0}/{_stepTrace.Branches.Count:N0}   corecte {r.Correct:N0}  incorecte {r.Incorrect:N0}  " +
                                $"adresa {r.WrongTarget:N0}   Ap = {r.Ap:F2}%";
        }

        // =====================================================================================
        //  GRAFICE
        // =====================================================================================

        private static double[] Values(IEnumerable<double> v) => v.ToArray();

        private async Task ChartArch()
        {
            if (!CheckTraces(out var traces)) return;
            var cfg = ReadConfig(); if (cfg == null) return;
            SetBusy(true, "Calcul grafic Ap = f(tip arhitectura)...");
            try
            {
                var archs = new[] { BtbType.DirectMapped, BtbType.FullyAssociative };
                var res = await Task.Run(() => archs.Select(a =>
                {
                    var c = cfg.Clone(); c.Type = a;
                    return traces.AsParallel().AsOrdered().Select(t => BtbSimulation.Run(c, t)).ToList();
                }).ToList());

                var cats = traces.Select(t => t.Name).ToList(); cats.Add("MEDIA");
                var series = new List<(string, double[])>();
                for (int i = 0; i < archs.Length; i++)
                {
                    var vals = res[i].Select(r => r.Ap).ToList(); vals.Add(BtbSimulation.MeanAp(res[i]));
                    series.Add((archs[i] == BtbType.DirectMapped ? "Mapat direct" : "Complet asociativ", vals.ToArray()));
                }
                chart.SetData($"Ap = f(tip arhitectura)  -  {cfg.Size} intrari, automat {cfg.Automaton.Definition}",
                    "Benchmark", ChartKind.Bars, cats, series);
                tabs.SelectedIndex = 3;
                status.Text = $"Media: mapat direct {series[0].Item2.Last():F2}%, complet asociativ {series[1].Item2.Last():F2}%";
            }
            finally { SetBusy(false); }
        }

        private async Task ChartSize()
        {
            if (!CheckTraces(out var traces)) return;
            var cfg = ReadConfig(); if (cfg == null) return;
            var sizes = new List<int>();
            foreach (var p in txtSizes.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (int.TryParse(p, out int v) && v > 0 && v <= 1_000_000) sizes.Add(v);
            if (sizes.Count == 0) { MessageBox.Show(this, "Lista de dimensiuni e invalida.", "Grafic"); return; }

            SetBusy(true, "Calcul grafic Ap = f(dimensiunea tabelei)...");
            try
            {
                bool perBench = chkPerBench.Checked;
                var archs = new[] { BtbType.DirectMapped, BtbType.FullyAssociative };
                // rezultat[arch][size][trace]
                var res = await Task.Run(() => archs.Select(a => sizes.Select(sz =>
                {
                    var c = cfg.Clone(); c.Type = a; c.Size = sz;
                    return traces.AsParallel().AsOrdered().Select(t => BtbSimulation.Run(c, t)).ToList();
                }).ToList()).ToList());

                var series = new List<(string, double[])>();
                for (int ai = 0; ai < archs.Length; ai++)
                {
                    string an = archs[ai] == BtbType.DirectMapped ? "Mapat direct" : "Complet asociativ";
                    if (perBench)
                        for (int ti = 0; ti < traces.Count; ti++)
                            series.Add(($"{traces[ti].Name} - {(ai == 0 ? "DM" : "CA")}", Values(res[ai].Select(l => l[ti].Ap))));
                    else
                        series.Add((an + " (media)", Values(res[ai].Select(l => BtbSimulation.MeanAp(l)))));
                }
                chart.SetData($"Ap = f(dimensiunea tabelei)  -  automat {cfg.Automaton.Definition}" +
                              (perBench ? "" : $", media pe {traces.Count} benchmark-uri"),
                    "Numar de intrari BTB", ChartKind.Lines, sizes.Select(s => s.ToString()).ToList(), series);
                tabs.SelectedIndex = 3;
                status.Text = "Grafic Ap = f(dim. tabelei) generat.";
            }
            finally { SetBusy(false); }
        }

        private async Task ChartAutomaton()
        {
            if (!CheckTraces(out var traces)) return;
            var cfg = ReadConfig(); if (cfg == null) return;
            var autos = new List<Automaton> { Automaton.Parse(Automaton.TwoBitDefault), Automaton.Parse(Automaton.OneBitDefault) };
            if (autos.All(a => a.Definition != cfg.Automaton.Definition)) autos.Add(cfg.Automaton);

            SetBusy(true, "Calcul grafic Ap = f(tip automat)...");
            try
            {
                var res = await Task.Run(() => autos.Select(a =>
                {
                    var c = cfg.Clone(); c.Automaton = a;
                    if (c.InitialState >= a.StateCount) c.InitialState = 0;
                    return traces.AsParallel().AsOrdered().Select(t => BtbSimulation.Run(c, t)).ToList();
                }).ToList());

                var cats = traces.Select(t => t.Name).ToList(); cats.Add("MEDIA");
                var series = new List<(string, double[])>();
                for (int i = 0; i < autos.Count; i++)
                {
                    var vals = res[i].Select(r => r.Ap).ToList(); vals.Add(BtbSimulation.MeanAp(res[i]));
                    string label = autos[i].Definition == Automaton.TwoBitDefault ? $"2 biti ({autos[i].Definition})"
                                 : autos[i].Definition == Automaton.OneBitDefault ? $"1 bit ({autos[i].Definition})"
                                 : $"curent ({autos[i].Definition})";
                    series.Add((label, vals.ToArray()));
                }
                chart.SetData($"Ap = f(tip automat)  -  {cfg.ArchName}, {cfg.Size} intrari", "Benchmark", ChartKind.Bars, cats, series);
                tabs.SelectedIndex = 3;
                status.Text = "Grafic Ap = f(tip automat) generat.";
            }
            finally { SetBusy(false); }
        }

        private async Task ChartBreakdown()
        {
            if (!CheckTraces(out var traces)) return;
            var cfg = ReadConfig(); if (cfg == null) return;
            SetBusy(true, "Calcul defalcare predictii...");
            try
            {
                var res = await Task.Run(() => traces.AsParallel().AsOrdered().Select(t => BtbSimulation.Run(cfg, t)).ToList());
                var cats = traces.Select(t => t.Name).ToList(); cats.Add("MEDIA");
                List<double> Col(Func<SimResult, double> f) { var l = res.Select(f).ToList(); l.Add(res.Average(f)); return l; }
                var series = new List<(string, double[])>
                {
                    ("Corecte", Col(r => r.Ap).ToArray()),
                    ("Incorecte", Col(r => r.IncorrectPct).ToArray()),
                    ("Incorecte datorita adresei", Col(r => r.WrongTargetPct).ToArray())
                };
                chart.YFromZero = true;
                chkYZero.Checked = true;
                chart.SetData($"Defalcarea predictiilor [%]  -  {cfg}", "Benchmark", ChartKind.Bars, cats, series);
                tabs.SelectedIndex = 3;
                status.Text = "Defalcare predictii generata.";
            }
            finally { SetBusy(false); }
        }

        private void SaveChart()
        {
            if (chart.Series.Count == 0) { MessageBox.Show(this, "Generati intai un grafic.", "Salvare"); return; }
            using var sfd = new SaveFileDialog { Filter = "Imagine PNG (*.png)|*.png", FileName = "grafic.png" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            using var bmp = chart.ToBitmap();
            bmp.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Png);
            status.Text = "Grafic salvat: " + sfd.FileName;
        }

        private void ExportCsv()
        {
            if (gridResults.Rows.Count == 0) { MessageBox.Show(this, "Rulati intai o simulare.", "Export"); return; }
            using var sfd = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "rezultate_btb.csv" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(";", gridResults.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)));
            foreach (DataGridViewRow row in gridResults.Rows)
                sb.AppendLine(string.Join(";", row.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value, CultureInfo.CurrentCulture))));
            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
            status.Text = "Rezultate exportate: " + sfd.FileName;
        }
    }
}
