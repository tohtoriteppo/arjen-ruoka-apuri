export interface HealthStatus {
  status: string;
  databaseConnected: boolean;
  stage: string;
}

export async function fetchHealth(): Promise<HealthStatus> {
  const response = await fetch('/api/health');
  if (!response.ok) {
    throw new Error(`Taustapalvelu vastasi tilakoodilla ${response.status}`);
  }
  return (await response.json()) as HealthStatus;
}
