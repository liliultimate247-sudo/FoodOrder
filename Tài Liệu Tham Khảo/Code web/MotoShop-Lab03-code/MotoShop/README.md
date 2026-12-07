# MotoShop – Lab 3 reference code (Controllers)

This package contains the Lab 2 models plus everything written in Lab 3
(Exercises 1–5), in the traditional C# style
used in the lab document. It has not been compiled by the author of this package:
build and run it once before using it as an answer key.

## How to use

1. Create the project: `dotnet new mvc -n MotoShop -f net10.0`
2. Copy the `Models`, `Data`, `Controllers` and `Views` folders over the new project.
3. In `Program.cs`:
   - add the lines of `Program.snippet.txt` (repository registrations);
   - add `app.UseRequestLocalization("vi-VN");` directly after
     `var app = builder.Build();`.
4. In `Views/Shared/_Layout.cshtml`, add the menu items and the TempData message
   block from `Views/Shared/_Layout.snippet.txt` (plus the Lab 2 items:
   Brands, Categories, Motorbikes, Report).
5. Run `dotnet run` and test the URLs listed in each exercise of the lab document.
