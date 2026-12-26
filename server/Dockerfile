FROM python:3.13-alpine
RUN adduser -D -u 1000 app && mkdir /data && chown app /data
COPY notchhud_server.py games.txt /app/
COPY site /app/site
USER app
VOLUME /data
EXPOSE 8080
HEALTHCHECK CMD wget -qO- http://127.0.0.1:8080/v1/hello || exit 1
CMD ["python", "-u", "/app/notchhud_server.py", "--port", "8080", "--data", "/data/notchhud.db"]
