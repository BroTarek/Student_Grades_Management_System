namespace StudentGradesApp.Views

open System.Drawing
open System.Windows.Forms

module Theme =

    let canvas = Color.FromArgb(244, 247, 251)
    let ink = Color.FromArgb(23, 39, 59)
    let muted = Color.FromArgb(70, 88, 108)
    let accent = Color.FromArgb(30, 81, 158)
    let private border = Color.FromArgb(218, 226, 236)
    let private headingFont = new Font(SystemFonts.MessageBoxFont.FontFamily, 21.0f, FontStyle.Bold)
    let private sectionFont = new Font(SystemFonts.MessageBoxFont.FontFamily, 12.0f, FontStyle.Bold)

    let heading text =
        new Label(Text = text, AutoSize = true, Font = headingFont, ForeColor = ink)

    let section text =
        new Label(Text = text, AutoSize = true, Font = sectionFont, ForeColor = ink)

    let label text =
        new Label(Text = text, AutoSize = true, ForeColor = muted)

    let stack padding =
        let table =
            new TableLayoutPanel(
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Padding = Padding(padding)
            )
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100.0f)) |> ignore
        table

    let addRow (table: TableLayoutPanel) gap (control: Control) =
        let row = table.RowCount
        table.RowCount <- row + 1
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize)) |> ignore
        control.Margin <- Padding(0, 0, 0, gap)
        control.Anchor <- AnchorStyles.Left ||| AnchorStyles.Right
        table.Controls.Add(control, 0, row)

    let actions () =
        new FlowLayoutPanel(AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false)

    let button text primary =
        let control = new Button(Text = text, AutoSize = true, Padding = Padding(12, 5, 12, 5))
        if primary then
            control.FlatStyle <- FlatStyle.Flat
            control.FlatAppearance.BorderSize <- 0
            control.BackColor <- accent
            control.ForeColor <- Color.White
        control

    let input name =
        new TextBox(AccessibleName = name, Margin = Padding(0))

    let passwordInput name =
        let password = input name
        password.UseSystemPasswordChar <- true
        let reveal = new CheckBox(Text = "Show password", AutoSize = true)
        reveal.CheckedChanged.Add(fun _ -> password.UseSystemPasswordChar <- not reveal.Checked)
        password, reveal

    let errorText () =
        new Label(
            AutoSize = true,
            ForeColor = Color.FromArgb(157, 28, 39),
            MaximumSize = Size(400, 0),
            AccessibleName = "Form error"
        )

    let authPage () =
        let page = new TableLayoutPanel(Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, BackColor = canvas)
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50.0f)) |> ignore
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 460.0f)) |> ignore
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50.0f)) |> ignore
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 50.0f)) |> ignore
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize)) |> ignore
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 50.0f)) |> ignore

        let body = stack 28
        body.Dock <- DockStyle.Fill
        body.BackColor <- Color.White
        page.Controls.Add(body, 1, 1)
        page, body

    let dialog title width =
        let window =
            new Form(
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.Dpi,
                AutoScaleDimensions = SizeF(96.0f, 96.0f),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ClientSize = Size(width, 0),
                BackColor = Color.White,
                ForeColor = ink
            )

        // The body is not docked: a docked child gives an auto-sizing form no width to
        // grow to, so some window managers (e.g. Wine) open the dialog collapsed.
        // Instead the body keeps its own minimum width and the form grows around it.
        let body = stack 20
        body.Dock <- DockStyle.None
        body.Location <- Point(0, 0)
        body.MinimumSize <- Size(width, 0)
        window.Controls.Add(body)
        let borderWidth = window.Width - window.ClientSize.Width
        window.MinimumSize <- Size(width + borderWidth, 0)
        window, body

    let grid name headers =
        let table =
            new DataGridView(
                AccessibleName = name,
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                GridColor = border,
                EnableHeadersVisualStyles = false
            )

        table.DefaultCellStyle.Padding <- Padding(4)
        table.ColumnHeadersDefaultCellStyle.BackColor <- Color.FromArgb(232, 239, 248)
        table.ColumnHeadersDefaultCellStyle.ForeColor <- ink
        table.AlternatingRowsDefaultCellStyle.BackColor <- Color.FromArgb(248, 250, 253)
        table.DefaultCellStyle.SelectionBackColor <- Color.FromArgb(218, 232, 251)
        table.DefaultCellStyle.SelectionForeColor <- ink

        for header, weight in headers do
            table.Columns.Add(new DataGridViewTextBoxColumn(HeaderText = header, FillWeight = weight)) |> ignore

        table
