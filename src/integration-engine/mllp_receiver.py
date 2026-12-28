import socketserver
import uuid
import re
from datetime import datetime, timezone

HOST = "127.0.0.1"
PORT = 2575

START_BLOCK = b"\x0b"
END_BLOCK = b"\x1c"
CARRIAGE_RETURN = b"\x0d"

MAX_MESSAGE_SIZE = 1024 * 1024


def generate_ack(message_id, ack_code):
    timestamp = datetime.now(timezone.utc).strftime(
        "%Y%m%d%H%M%S+0000"
    )

    ack_id = uuid.uuid4().hex[:20].upper()

    segments = [
        f"MSH|^~\\&|INTEGRATION|HEALTHCONNECT|PAS|"
        f"HEALTHCONNECT|{timestamp}||ACK^A04^ACK|"
        f"{ack_id}|T|2.5",
        f"MSA|{ack_code}|{message_id}"
    ]

    return "\r".join(segments) + "\r"


def process_message(message):
    segments = message.strip("\r").split("\r")

    header = segments[0].split("|")

    if header[0] != "MSH" or len(header) < 12:
        raise ValueError("Invalid HL7 header")

    message_id = header[9]

    if not re.fullmatch(r"[A-Za-z0-9-]{1,20}", message_id):
        raise ValueError("Invalid message control ID")

    segment_types = {
        segment.split("|")[0] for segment in segments
    }

    required_segments = {"MSH", "EVN", "PID", "PV1"}

    if (
        header[8] != "ADT^A04^ADT_A01"
        or header[10] != "T"
        or header[11] != "2.5"
    ):
        ack_code = "AR"

    elif not required_segments.issubset(segment_types):
        ack_code = "AE"

    else:
        ack_code = "AA"

    print(f"Message ID: {message_id} | ACK: {ack_code}")

    return generate_ack(message_id, ack_code)


class MLLPHandler(socketserver.StreamRequestHandler):

    def handle(self):
        self.connection.settimeout(10)

        try:
            if self.rfile.read(1) != START_BLOCK:
                return

            payload = bytearray()

            while True:
                chunk = self.rfile.read(1)

                if not chunk:
                    raise ValueError("Incomplete MLLP message")

                if chunk == END_BLOCK:
                    if self.rfile.read(1) != CARRIAGE_RETURN:
                        raise ValueError("Invalid MLLP terminator")
                    break

                payload.extend(chunk)

                if len(payload) > MAX_MESSAGE_SIZE:
                    raise ValueError("Message exceeds size limit")

            message = payload.decode("utf-8")

            ack = process_message(message)

            response = (
                START_BLOCK
                + ack.encode("utf-8")
                + END_BLOCK
                + CARRIAGE_RETURN
            )

            self.wfile.write(response)

        except (ValueError, OSError) as error:
            print(f"Message processing failed: {error}")


class MLLPServer(socketserver.ThreadingTCPServer):
    allow_reuse_address = True
    daemon_threads = True


if __name__ == "__main__":

    with MLLPServer((HOST, PORT), MLLPHandler) as server:

        print("HealthConnect Integration Engine started")
        print(f"Listening on {HOST}:{PORT}")

        server.serve_forever()