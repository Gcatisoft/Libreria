"""Convierte los dumps de MySQL (HeidiSQL) en INSERTs para PostgreSQL/Supabase.

Uso:
    python -I supabase/convertir_dumps.py <carpeta_con_los_.sql> supabase/02_data.sql

Busca en la carpeta un archivo por tabla (Articulos.sql, Pedido.sql, ...; se
aceptan prefijos en el nombre) y escribe un unico archivo de datos.
"""
import pathlib
import re
import sys

# Orden de carga (Pedido antes que PedidoDetalle por la foreign key).
TABLAS = ["Usuarios", "Articulos", "Precios", "Pedido", "PedidoDetalle", "PedidoAlumnos"]

# En MySQL "ID" e "Id" son lo mismo; en Postgres no. La columna se llama como
# la propiedad del modelo C#: solo Articulos usa "ID".
def nombre_columna(tabla, col):
    if col == "ID" and tabla != "Articulos":
        return "Id"
    return col

STRING = re.compile(r"'((?:[^'\\]|\\.)*)'")


def convertir_valores(valores):
    # bit(1) de MySQL -> boolean
    valores = re.sub(r"\bb'1'", "true", valores)
    valores = re.sub(r"\bb'0'", "false", valores)

    # MySQL usa \n, \', \\ dentro de strings; en Postgres eso solo vale con E'...'
    def lit(m):
        s = m.group(1)
        return f"E'{s}'" if "\\" in s else f"'{s}'"

    return STRING.sub(lit, valores)


def extraer_insert(texto, tabla):
    m = re.search(
        r"INSERT INTO `" + tabla + r"` \(([^)]*)\) VALUES\s*(.*?\));\s*$",
        texto,
        re.S | re.M,
    )
    if not m:
        raise SystemExit(f"No se encontro el INSERT de {tabla}")
    cols = [c.strip().strip("`") for c in m.group(1).split(",")]
    cols_pg = ", ".join(f'"{nombre_columna(tabla, c)}"' for c in cols)
    return f'INSERT INTO "{tabla}" ({cols_pg}) VALUES\n{convertir_valores(m.group(2))};\n'


def main():
    origen = pathlib.Path(sys.argv[1])
    destino = pathlib.Path(sys.argv[2])
    salida = [
        "-- Datos migrados desde MySQL. Ejecutar despues de 01_schema.sql.\n",
        "BEGIN;\n",
    ]
    for tabla in TABLAS:
        archivos = [p for p in origen.glob("*.sql") if re.fullmatch(r"(.*-)?" + tabla + r"\.sql", p.name)]
        if len(archivos) != 1:
            raise SystemExit(f"Se esperaba un archivo para {tabla}, hay {len(archivos)}")
        texto = archivos[0].read_text(encoding="utf-8-sig")
        salida.append(f"\n-- {tabla}\n")
        salida.append(extraer_insert(texto, tabla))

    # Las columnas identity no avanzan al insertar IDs explicitos: las ajusto
    # para que el proximo INSERT de la app no choque con un ID existente.
    salida.append("\n-- Ajuste de secuencias\n")
    for tabla in TABLAS:
        pk = "ID" if tabla == "Articulos" else "Id"
        salida.append(
            f"SELECT setval(pg_get_serial_sequence('\"{tabla}\"', '{pk}'), "
            f'(SELECT COALESCE(MAX("{pk}"), 1) FROM "{tabla}"));\n'
        )
    salida.append("\nCOMMIT;\n")
    destino.write_text("".join(salida), encoding="utf-8")
    print(f"Escrito {destino}")


if __name__ == "__main__":
    main()
