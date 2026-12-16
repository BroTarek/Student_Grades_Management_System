namespace StudentGradesApp.Views

open System.Drawing
open System.Windows.Forms
open StudentGradesApp

module ProfilePanel =

    let view (user: RegisteredUser) (record: StudentRecord option) =
        let panel = Theme.stack 16
        panel.BackColor <- Color.White

        let lines =
            match record with
            | Some student ->
                let average =
                    if student.Exams.IsEmpty then "No graded exams"
                    else sprintf "Average %.1f%%" (Domain.calculateAverage student.Exams)

                [ student.Name; student.Email; sprintf "Grade %d   |   %s" student.Grade average ]
            | None -> [ user.Name; user.Email ]

        Theme.section (if Domain.isAdmin user.Role then "Teacher Profile" else "Student Profile") |> Theme.addRow panel 6

        for line in lines do
            let value = Theme.label line
            value.MaximumSize <- Size(660, 0)
            Theme.addRow panel 4 value

        panel
