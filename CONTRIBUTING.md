# Convenciones de código de SIGA

Aplican a Blazor, a la API y a Expo. El objetivo es poder leer cada paso sin
buscar varias instrucciones en la misma línea.

- En C# y Razor, usá cuatro espacios para indentar. Dejá las llaves de los
  bloques C# en sus propias líneas.
- En JavaScript, JSX, CSS y HTML, usá dos espacios para indentar.
- En los métodos, dejá una instrucción por línea y una línea en blanco entre
  pasos distintos, por ejemplo, entre validar, consultar y guardar. Agrupá las
  declaraciones que pertenecen al mismo paso.
- Separá un método del siguiente con una línea en blanco. No agregues líneas
  entre instrucciones que forman parte de una misma acción.
- En Razor, separá los bloques de interfaz y las secciones de código. Si una
  etiqueta tiene muchos atributos, podés ponerlos en líneas separadas.
- No reformatees código de terceros, migraciones generadas ni archivos de
  bloqueo de dependencias. Hacé los cambios de estilo en un commit separado
  de las correcciones funcionales.

Visual Studio toma las reglas de `.editorconfig`. Desde la raíz, comprobá
el formato C# y el de los archivos web y Expo con:

```sh
dotnet format whitespace --folder . --include src tests --exclude src/Siga.Api/Data/Migrations src/Siga.Api/bin src/Siga.Api/obj src/Siga.Web/bin src/Siga.Web/obj src/Siga.Mobile/node_modules tests/Siga.Checks/bin tests/Siga.Checks/obj --verify-no-changes
npx --yes prettier@3.6.2 --check "src/**/*.{js,jsx,css,html}"
```

Para aplicar el formato, quitá `--verify-no-changes` en C# y reemplazá
`--check` por `--write` en Prettier. En Razor, revisá la indentación del código
y las secciones de interfaz en el editor; el comando C# no formatea los
archivos `.razor`. Para la prueba HTTP escrita en Python, usá
`black --line-length 110 tests/verify_http.py`.
