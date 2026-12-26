"""Faz as vezes do Docker onde o GitHub não o oferece (Windows e macOS): responde certo a tudo e cria o arquivo da cópia."""
import os, sys

a = sys.argv[1:]
with open(os.environ["DOCKER_FALSO_LOG"], "a", encoding="utf-8") as f:
    f.write(" ".join(a) + "\n")
if a[:2] == ["volume", "inspect"]:
    sys.exit(0 if os.environ.get("DOCKER_FALSO_VOLUME") else 1)
if "cp" in a and a[-2].startswith("db:"):
    open(a[-1], "wb").write(b"copia")
elif "pg_dump" in a:
    print("copia")
print("andamento do docker", file=sys.stderr)
