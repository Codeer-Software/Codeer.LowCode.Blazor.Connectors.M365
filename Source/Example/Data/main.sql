-- データソース Main (SQLite) の表: ログインするユーザーと一時ファイル。SharePoint のデータはここに置かない
-- 初期ユーザー: admin / admin
-- is_admin が 1 のユーザーだけがユーザーの管理 (モジュール UserAdmin) を使える。それ以外は自分の行だけ読める (AppUser)
-- hash / salt が空のユーザーはパスワードでは入れない
CREATE TABLE app_users (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    user_name TEXT NOT NULL UNIQUE,
    name TEXT,
    email TEXT,
    hash TEXT NOT NULL DEFAULT '',
    salt TEXT NOT NULL DEFAULT '',
    session_stamp TEXT,
    is_admin INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE temporary_files (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    guid TEXT NOT NULL,
    created_date_time TEXT NULL
);

INSERT INTO app_users (id, user_name, name, email, hash, salt, is_admin) VALUES
(1, 'admin', '管理者', NULL, 'pUNVPHEWYngAim7aUFjf6kWtIROxrpzJPprcipyPujw=', 'CPYn8K+ecURogSHP5KTZ04lEbiAjZoq9wvwk5aIAQQg=', 1);
