import os, psycopg2, dj_database_url
from dotenv import load_dotenv
load_dotenv(r"C:\StufForViv\inventory-management-webapp\inventory_management_web_app\Inventory_management_django_backend\.env")
cfg = dj_database_url.parse(os.environ["DATABASE_URL"])
print("dev db name:", cfg["NAME"], "| host:", cfg["HOST"])
conn = psycopg2.connect(dbname="postgres", user=cfg["USER"], password=cfg["PASSWORD"], host=cfg["HOST"], port=cfg["PORT"] or 5432)
conn.autocommit = True
cur = conn.cursor()
cur.execute("SELECT 1 FROM pg_database WHERE datname='inventory_audit'")
if cur.fetchone():
    print("inventory_audit already exists")
else:
    cur.execute("CREATE DATABASE inventory_audit")
    print("created inventory_audit")
