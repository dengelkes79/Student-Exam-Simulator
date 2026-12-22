# Student Exam Simulator

A Windows desktop app for taking practice exams created in CertExam Designer. Open a compatible `.cesx` file, take a timed practice exam, and review your score.

## Install on Windows

Use the Windows x64 Setup executable on a Windows 11 x64 PC. Setup installs per user and includes the .NET 10 runtime. The app uses the Microsoft Edge WebView2 Evergreen Runtime to display the exam library, questions, and reports. If it is missing, install it from [Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/) before opening the app.

1. Run Setup, then open **Student Exam Simulator** from Start.
2. In the exam library, select **Add exam…** and choose your `.cesx` file. Setup installs **Student Edition Walkthrough.cesx** in the app's `Samples` folder, which you can open from the Start menu. Copy the sample to a folder you control if you want to keep it after uninstalling.
3. Choose a practice set, start the exam, and submit your answers. Open the score report to review the result.

The student player supports selected-response, matrix, sequencing, log analysis, vulnerability management review, and reporting and communication review questions. Review PBQs with written decision components require a valid auto-score rubric configured in CertExam Designer. Log analysis questions with only automatically graded findings can be taken without a written rubric. Instructor-scored written responses require the designer's coached workflow.

The walkthrough contains three original practice questions and their answer keys. Use exam files from sources you trust. Exam files are intended for practice, and their embedded answer keys are accessible to anyone with the file. Candidate names and attempt history are stored locally under `%LOCALAPPDATA%\CertExamStudio\Student`.

## Uninstall

Close every Student Exam Simulator window, then uninstall **Student Exam Simulator** from **Settings → Apps → Installed apps**. Uninstall removes the app, its Start menu shortcuts, and its browser cache. Exams you imported, reports you exported, and saved attempt history remain available.

## Build Setup from source

On Windows, install the .NET 10 SDK and Inno Setup 6. From the repository root, run:

```powershell
./scripts/package-windows.ps1 -Version 0.1.0 -OutputDirectory ./release
```

The script writes the Windows x64 installer and a SHA-256 checksum. Use the checksum to verify the download with `Get-FileHash -Algorithm SHA256`.

## License

Student Exam Simulator is available under the [MIT license](LICENSE.txt). The installer includes notices for its bundled dependencies.
