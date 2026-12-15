# SQLite fixture

Test tạo DB dưới `Build/Tests` hoặc thư mục tạm dành riêng cho ca thử. Các test thêm dữ liệu tổng hợp trong mã test. Fixture công thức LuaJIT dùng đầu vào tổng hợp và kết quả trích từ hàm gốc, ở `Server/tests/GameServer.BattleTests/Fixtures`. DB người chơi thật chỉ dùng để tạo bản sao kiểm tra migration và không đưa lên Git.
