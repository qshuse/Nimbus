-- Database cho LightRAG (KV, vector, graph, doc status). Chỉ chạy khi khởi tạo volume mới.
CREATE DATABASE lightrag;
\connect lightrag
CREATE EXTENSION IF NOT EXISTS vector;
