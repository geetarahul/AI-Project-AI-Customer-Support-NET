# AI Customer Support Bot (.NET 10)

An AI-powered customer support automation platform built on **.NET 10**, designed to monitor incoming customer support requests, classify issues automatically, draft or send intelligent responses grounded in a Markdown knowledge base, and store conversation/ticket state in **MongoDB**.

---

## What This Project Is Made For

- **Automated Issue Classification:** Uses an LLM classifier to categorize incoming support messages by product and problem type.
- **Knowledge-Base-Grounded Support Agent:** Generates accurate, context-aware customer responses using the Markdown files in `src/AISupportBot.API/knowledge-base/`.
- **Background Polling & Integrations:** Polls external messaging sources (e.g., Gmail/Google APIs), applies resilience policies (`Polly.Core`), and persists operational data in MongoDB.
- **Operator Dashboard & Evaluation:** Provides a management dashboard interface and includes dedicated evaluation scripts (`AISupportBot.Scripts`) to measure classifier and support agent quality.

---

## Solution Architecture

The solution follows a layered **.NET 10** architecture with Central Package Management (`Directory.Build.props` & `Directory.Packages.props`):

```text
src/
├── AISupportBot.API/             # ASP.NET Core host, AI pipeline (Classifier, SupportAgent), Features, knowledge-base
├── AISupportBot.Application/     # Core business logic and use cases
├── AISupportBot.Infrastructure/  # External integrations (MongoDB, Google/Email APIs)
└── AISupportBot.Scripts/         # Offline AI evaluation scripts (Evals)
```

### Key Technologies
- **Runtime:** `.NET 10` (`net10.0`)
- **AI Stack:** `Microsoft.Extensions.AI`, `Microsoft.Extensions.AI.OpenAI`
- **Resilience:** `Polly.Core`
- **Database:** MongoDB 7.0 (containerized)
- **Containerization:** Multi-stage `Dockerfile` (`sdk:10.0` → `aspnet:10.0`, non-root `$APP_UID`, port `8080`)
- **Cloud & IaC:** Google Cloud Platform (GKE Autopilot, Compute Engine, Artifact Registry, Secret Manager, Cloud Build) managed **100% by Terraform**

---

## Cloud Deployment Architecture (GCP + Terraform)

All cloud infrastructure **and** Kubernetes workloads are managed in a single `terraform/` configuration, designed for **low-cost testing** and **one-click deploy/destroy** via **Cloud Build**:

```mermaid
flowchart LR
    Dev["Developer / GitHub Trigger"] --> CB["Cloud Build (cloudbuild.yaml)"]
    CB -->|"1. terraform apply (infra)"| TF["Terraform (GCS Remote State)"]
    CB -->|"2. docker build & push"| AR["Artifact Registry"]
    CB -->|"3. terraform apply (k8s)"| GKE["GKE Autopilot Cluster"]

    TF --> VM["Compute Engine VM (e2-micro SPOT)\nDocker: MongoDB 7.0\nInternal VPC only"]
    TF --> SM["GCP Secret Manager\n(Empty containers only)"]
    TF --> AR
    TF --> GKE

    GKE -->|"Internal IP :27017\n(Firewall: 10.0.0.0/8)"| VM
    GKE -->|"Workload Identity +\nSecret Manager CSI"| SM
    GKE --> Pod["aisupport-api Pod\n(Spot, 250m CPU / 512Mi RAM)\nService: ClusterIP"]
```

### Repository Deployment Files
- [Dockerfile](Dockerfile) & [.dockerignore](.dockerignore) — Multi-stage `.NET 10` image build (excludes local `.env`, credentials, build artifacts, and tests).
- [terraform/versions.tf](terraform/versions.tf) — `hashicorp/google` (`~> 6.0`) and `hashicorp/kubernetes` (`~> 2.35`) providers with GCS remote state backend.
- [terraform/variables.tf](terraform/variables.tf) — Project, region, zone, cluster, repository, VM, namespace, and secret container names.
- [terraform/main.tf](terraform/main.tf) — Enables required GCP APIs and provisions:
  - Low-cost `e2-micro` **SPOT** MongoDB VM (`15GB pd-standard` boot disk, Docker `mongo:7.0`, no public IP)
  - Internal-only firewall rule (`tcp:27017` from `10.0.0.0/8`)
  - Empty Secret Manager secret containers *(no values are stored in code or Terraform)*
  - Artifact Registry Docker repository
  - GKE Autopilot cluster with Secret Manager add-on & Workload Identity
  - IAM binding granting the `ai-support` namespace read access to Secret Manager
- [terraform/kubernetes.tf](terraform/kubernetes.tf) — Manages the `ai-support` namespace, non-sensitive `ConfigMap`, Spot `Deployment`, `ClusterIP` `Service` (\$0), and optional `SecretProviderClass` CRD.
- [terraform/outputs.tf](terraform/outputs.tf) — Outputs the MongoDB internal IP, GKE cluster name, Artifact Registry URL, and created secret IDs.
- [cloudbuild.yaml](cloudbuild.yaml) — One-click deploy pipeline (`terraform apply` infra → `docker build` → `docker push` → `terraform apply` Kubernetes).
- [cloudbuild-destroy.yaml](cloudbuild-destroy.yaml) — One-click teardown pipeline (`terraform destroy -auto-approve`).

---

## One-Click Deployment Guide

> **Security Note:** Never commit `.env` files, API keys, OAuth tokens, passwords, or `credentials.json` to version control. Local configuration files are ignored, and Terraform creates only **empty** Secret Manager containers whose values you populate securely in GCP.

### Prerequisites (One-Time Setup)
1. Authenticate and select your GCP project:
   ```powershell
   gcloud auth login
   gcloud config set project <YOUR_PROJECT_ID>
   ```
2. Enable bootstrap APIs:
   ```powershell
   gcloud services enable cloudbuild.googleapis.com storage.googleapis.com cloudresourcemanager.googleapis.com
   ```
3. Create a GCS bucket for Terraform remote state, then uncomment the `backend "gcs"` block in `terraform/versions.tf`:
   ```powershell
   gcloud storage buckets create gs://<YOUR_PROJECT_ID>-tfstate --location=asia-south1 --uniform-bucket-level-access
   ```
4. Grant the Cloud Build service account the roles needed to run Terraform, manage IAM bindings, and deploy to GKE:
   ```powershell
   $PROJECT_NUMBER = gcloud projects describe <YOUR_PROJECT_ID> --format="value(projectNumber)"
   $CB_SA = "$PROJECT_NUMBER-compute@developer.gserviceaccount.com"

   gcloud projects add-iam-policy-binding <YOUR_PROJECT_ID> --member="serviceAccount:$CB_SA" --role="roles/editor"
   gcloud projects add-iam-policy-binding <YOUR_PROJECT_ID> --member="serviceAccount:$CB_SA" --role="roles/container.admin"
   gcloud projects add-iam-policy-binding <YOUR_PROJECT_ID> --member="serviceAccount:$CB_SA" --role="roles/resourcemanager.projectIamAdmin"
   ```
   *(If your project uses the legacy Cloud Build SA `<PROJECT_NUMBER>@cloudbuild.gserviceaccount.com`, grant the same roles to it as well.)*

### Deploy (One Command or Cloud Build Trigger)
```powershell
gcloud builds submit --config cloudbuild.yaml .
```
Or attach `cloudbuild.yaml` to a **Cloud Build Trigger** in the GCP Console for a literal button-click deployment.

### Configure Runtime Secrets (After First Deploy)
1. Fetch the MongoDB VM's internal IP:
   ```powershell
   gcloud compute instances describe mongo-server --zone=asia-south1-a --format="value(networkInterfaces[0].networkIP)"
   ```
2. Populate your secret values in **GCP Console → Secret Manager** (or via `gcloud secrets versions add <SECRET_NAME> --data-file=-`), pointing the database connection string to the VM's internal IP on port `27017`.
3. Uncomment the `SecretProviderClass` resource and CSI volume blocks in `terraform/kubernetes.tf`, then re-run `cloudbuild.yaml`.

### Test Locally (No Paid Load Balancer)
The service uses `ClusterIP` to avoid paid external Load Balancer charges during testing. Forward the port locally:
```powershell
kubectl -n ai-support port-forward svc/aisupport-api-service 8080:80
```
Then open `http://localhost:8080`.

### Tear Down (Stop Billing)
When you are finished testing, destroy all Terraform-managed resources in one click:
```powershell
gcloud builds submit --config cloudbuild-destroy.yaml .
```

---

## Low-Cost Design Choices
- **GKE Autopilot:** First cluster waives the management fee; bills only for pod requests (`250m` CPU / `512Mi` RAM).
- **Spot Capacity:** Both the MongoDB VM (`e2-micro`, `SPOT`) and the API pod (`cloud.google.com/gke-spot: "true"`) use Spot pricing.
- **Single Boot Disk:** MongoDB data sits on a single `15GB pd-standard` boot disk (no extra attached disk charge).
- **No External Load Balancer:** Uses `ClusterIP` + `kubectl port-forward` for testing (\$0).
- **No Public MongoDB Exposure:** Port `27017` is reachable only from inside the VPC (`10.0.0.0/8`).
