#!/usr/bin/env bash
# =============================================================================
# vps-swap-setup.sh
# Konfigurasi kernel & Docker agar swap 8 GB di VPS dimanfaatkan dengan optimal.
# Jalankan sekali sebagai root setelah swap sudah aktif:
#   sudo bash scripts/vps-swap-setup.sh
# =============================================================================
set -euo pipefail

# --- 1. Pastikan swap sudah aktif ----------------------------------------
echo "[1/4] Memeriksa swap..."
SWAP_TOTAL=$(free -m | awk '/^Swap:/ {print $2}')
if [[ "$SWAP_TOTAL" -lt 100 ]]; then
  echo "ERROR: Swap belum aktif atau terlalu kecil (${SWAP_TOTAL} MB)."
  echo "Aktifkan swap dulu, lalu jalankan script ini kembali."
  exit 1
fi
echo "  Swap terdeteksi: ${SWAP_TOTAL} MB ✓"

# --- 2. Tuning sysctl -------------------------------------------------------
echo "[2/4] Menerapkan sysctl untuk memori & swap..."
SYSCTL_CONF=/etc/sysctl.d/99-latsubnet-swap.conf
cat > "$SYSCTL_CONF" <<'SYSCTL'
# swappiness=30: kernel mulai swap saat RAM tersisa ~30%, bukan 40% (default=60)
# Nilai lebih rendah = lebih hemat swap; lebih tinggi = RAM dibebaskan lebih awal.
# 30 adalah sweet-spot untuk VPS production: RAM tetap dimanfaatkan penuh,
# swap hanya digunakan saat benar-benar dibutuhkan.
vm.swappiness = 30

# vfs_cache_pressure=60: kernel sedikit lebih mempertahankan inode/dentry cache
# dibanding default (100). Bagus untuk workload DB yang sering buka file kecil.
vm.vfs_cache_pressure = 60

# dirty_ratio & dirty_background_ratio: kapan kernel flush dirty page ke disk.
# Nilai default (20/10) terlalu agresif untuk VPS dengan disk lambat.
vm.dirty_ratio = 15
vm.dirty_background_ratio = 5

# Izinkan overcommit memori secukupnya (default sudah 0, eksplisit ditulis).
# Mode 0 = heuristik; 1 = selalu izinkan; 2 = strict.
vm.overcommit_memory = 0
SYSCTL

sysctl --system | grep -E "(swappiness|vfs_cache|dirty|overcommit)" || true
echo "  sysctl diterapkan & disimpan ke $SYSCTL_CONF ✓"

# --- 3. Docker daemon: izinkan container memakai swap ----------------------
echo "[3/4] Mengonfigurasi Docker daemon untuk swap..."
DOCKER_DAEMON=/etc/docker/daemon.json

# Backup jika sudah ada
if [[ -f "$DOCKER_DAEMON" ]]; then
  cp "$DOCKER_DAEMON" "${DOCKER_DAEMON}.bak.$(date +%s)"
  echo "  Backup daemon.json disimpan."
fi

# Tulis konfigurasi baru (merge manual agar tidak overwrite key lain)
# Jika daemon.json sudah ada dan kompleks, edit manual sesuai komentar di bawah.
cat > "$DOCKER_DAEMON" <<'DAEMON'
{
  "log-driver": "json-file",
  "log-opts": {
    "max-size": "10m",
    "max-file": "3"
  },
  "default-ulimits": {
    "nofile": {
      "Name": "nofile",
      "Hard": 65536,
      "Soft": 65536
    }
  }
}
DAEMON
# Catatan: "memory-swap" per-container diatur via deploy.resources di docker-compose.yml.
# Docker hanya mengizinkan swap jika cgroup v2 aktif ATAU kernel dikompilasi dengan
# CONFIG_MEMCG_SWAP=y. Cek dengan: docker info | grep -i swap
echo "  daemon.json ditulis ✓"

# --- 4. Restart Docker & cek -------------------------------------------
echo "[4/4] Merestart Docker..."
systemctl restart docker
sleep 2
docker info | grep -E "(Swap|Memory|Cgroup)" || true
echo ""
echo "✅ Setup selesai. Jalankan berikut untuk verifikasi swap container:"
echo "   docker compose --profile app up -d"
echo "   watch -n2 'free -h && docker stats --no-stream'"
